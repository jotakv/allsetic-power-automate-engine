using Allsetic.PowerAutomate;

try
{
    using var cancel = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cancel.Cancel();
    };
    var cli = args.ToList();
    const string usage = "connect | inspect-solution | inspect-flow | export-flow | list-connections | validate/plan/diff/apply/verify/check-dependencies <yaml> [--flow name] | enable/disable <name> [--schema path] | export <solution> [--env alias] [--approve-updates for apply]";
    Check(cli.Count > 0, usage);
    var cmd = cli[0];
    cli.RemoveAt(0);
    var lifecycle = cmd is "enable" or "disable";
    var single = lifecycle || cmd is "inspect-flow" or "export-flow";
    var json = cli.Remove("--json");
    Check(!json || cmd is "plan" or "diff", usage);
    var approve = cli.Remove("--approve-updates");
    var expectOn = cli.Remove("--expect-enabled");
    Check(!expectOn || cmd == "verify", usage);
    string Option(string name, string fallback)
    {
        var i = cli.IndexOf(name);
        if (i < 0)
            return fallback;
        Check(i + 1 < cli.Count && !cli[i + 1].StartsWith("--"), usage);
        var value = cli[i + 1];
        cli.RemoveRange(i, 2);
        return value;
    }

    var env = Option("--env", "local");
    var flowFilter = Option("--flow", "");
    var schemaPath = single ? Option("--schema", "schemas/flows.yaml") : cli.FirstOrDefault();
    Check((single || cmd is "inspect-solution" or "list-connections" or "check-dependencies" or "validate" or "connect" or "plan" or "diff" or "apply" or "verify" or "export") && cli.Count == (cmd is "connect" or "list-connections" ? 0 : 1) && (!approve || cmd == "apply") && (flowFilter == "" || cmd is "validate" or "check-dependencies" or "plan" or "diff" or "apply" or "verify"), usage);
    Guid inspectId = default;
    var byId = (cmd is "inspect-flow" or "export-flow") && Guid.TryParseExact(cli[0],"D",out inspectId);
    var schema = byId || cmd is "export" or "connect" or "inspect-solution" or "list-connections" ? null : Schema.Load(schemaPath!);
    var flows = schema?.Flows.Select(FlowTemplateEngine.Compile).ToList() ?? [];
    if (flowFilter != "")
    {
        flows = flows.Where(x => x.Flow.Name == flowFilter).ToList();
        Check(flows.Count == 1, "Unknown flow key");
    }

    if (cmd == "validate")
    {
        Console.WriteLine($"Valid offline: {flows.Count} flow(s)");
        return 0;
    }

    if (single && !byId)
    {
        flows = flows.Where(x => x.Flow.Name == cli[0]).ToList();
        Check(flows.Count == 1, "Unknown flow key");
    }

    var config = Settings.Load(env);
    var settings = config.Dataverse;
    if (lifecycle || cmd == "apply")
        config.Execution.AuthorizeWrite();
    using var http = await DataverseConnection.Open(settings, cancel.Token);
    var api = new DataverseApi(http, cancel.Token);
    var who = await api.Get("WhoAmI");
    var org = Guid.Parse(who["OrganizationId"]!.ToString());
    if (!json)
        Console.WriteLine($"{http.BaseAddress!.Host} organization {org}");
    if (cmd == "connect")
        return 0;
    var solution = schema?.Solution.Name ?? Key(byId || cmd == "list-connections" ? settings.Solution : cli[0]);
    Check(Guid.TryParse(settings.OrganizationId, out var expected) && expected == org && settings.Solution == solution, "BLOCKED check OrganizationId and Solution");
    var engine = new FlowEngine(api, solution, Guid.Parse(who["UserId"]!.ToString()));
    var scope = await engine.Inspect();
    if (!json)
        Console.WriteLine($"{solution} managed={scope.Managed} publisher={scope.Publisher} workflowComponents={scope.Workflows.Count}");
    if (cmd == "inspect-solution")
        return 0;
    if (cmd == "list-connections")
    {
        await Diagnostics.Connections(api, scope);
        return 0;
    }

    if (cmd is "inspect-flow" or "export-flow")
    {
        var flow = byId ? null : flows.Single().Flow;
        await engine.InspectFlow(scope, flow?.WorkflowId ?? inspectId, flow?.DisplayName, cmd == "export-flow");
        return 0;
    }

    if (cmd == "check-dependencies")
    {
        foreach (var flow in flows)
        {
            await FlowTemplateRegistry.For(flow.Flow).Resolve(api, scope, flow.Flow);
            Console.WriteLine($"{flow.Flow.Name} RESOLVED RUNTIME_UNVERIFIED");
        }

        return 0;
    }

    if (cmd == "export")
    {
        await engine.Export(scope);
        return 0;
    }

    var plans = new List<Plan>();
    foreach (var d in flows)
    {
        try
        {
            plans.Add(await engine.Read(d, scope, cmd == "disable"));
        }
        catch (Block e)
        {
            plans.Add(new(d, e.Message.StartsWith("WAIT") ? "WAIT" : e.Message.StartsWith("CONFLICT") ? "CONFLICT" : "BLOCKED", e.Message));
        }

        if (!json)
            plans[^1].Print();
    }

    if (json)
        Console.WriteLine(Diagnostics.Json(plans));
    if (lifecycle)
        await engine.SetState(plans.Single(), scope, cmd == "enable", config.Execution.AllowFlowActivation);
    else if (cmd == "apply")
        await engine.Apply(plans, scope, approve);
    else if (cmd == "verify")
        return plans.All(p => p.Status == "NO CHANGE" && p.State == (expectOn ? 1 : 0)) ? 0 : 2;
    else if (plans.Any(p => !p.CanApply(true)))
        return 2;
    return 0;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled. Verify pending writes before retry");
    return 130;
}
catch (Block e)
{
    Console.Error.WriteLine(e.Message);
}
catch (YamlDotNet.Core.YamlException e)
{
    Console.Error.WriteLine($"Invalid YAML near line {e.Start.Line}");
}
catch (Exception e)
{
    Console.Error.WriteLine($"BLOCKED {e.GetType().Name}. Check input, credentials and service availability.");
}

return 1;
