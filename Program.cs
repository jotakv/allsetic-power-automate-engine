using System.Diagnostics;
using Allsetic.PowerAutomate;

var sw = Stopwatch.StartNew();
var cmd = "";
var env = "local";
var json = false;

try
{
    using var cancel = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) =>
    {
        e.Cancel = true;
        cancel.Cancel();
    };
    var cli = args.ToList();
    if (cli.SequenceEqual(["list-connectors"]) || cli.SequenceEqual(["list-connectors", "--json"]))
    {
        Console.WriteLine(JsonSerializer.Serialize(ConnectorCatalog.Modes));
        return 0;
    }
    const string usage = "connect | inspect-solution | inspect-flow | export-flow | sanitize-export <snapshot.json> --output <template.json> | list-connectors | list-connections | list-connection-references | inspect-connection <id> | inspect-connection-reference <logicalName> | validate/plan/diff/apply/verify/check-dependencies <yaml> [--flow name] | enable/disable <name> [--schema path] | export <solution> [--env alias] [--approve-updates for apply] [--json]";
    Check(cli.Count > 0, usage);
    cmd = cli[0];
    cli.RemoveAt(0);
    var connectionCommand = cmd is "list-connections" or "list-connection-references" or "inspect-connection" or "inspect-connection-reference";
    var rebind = cli.Remove("--approve-connection-rebind");
    Check(!rebind || cmd == "apply", usage);
    var lifecycle = cmd is "enable" or "disable";
    var single = lifecycle || cmd is "inspect-flow" or "export-flow";
    json = cli.Remove("--json");
    Check(!json || connectionCommand || cmd is "validate" or "sanitize-export" or "inspect-solution" or "plan" or "diff" or "apply" or "verify" or "enable" or "disable" or "export" or "check-dependencies", usage);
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

    if (cmd == "sanitize-export")
    {
        var outputPath = Option("--output", "");
        Check(cli.Count == 1 && !string.IsNullOrWhiteSpace(outputPath), usage);
        var inputPath = cli[0];
        Check(File.Exists(inputPath), $"Snapshot file missing: {inputPath}");
        var raw = JsonNode.Parse(File.ReadAllText(inputPath), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })
            ?? throw new Block("Invalid snapshot JSON");
        var (sanitized, stripped) = TemplateSanitizer.SanitizeSnapshot(raw);
        var serialized = TemplateSanitizer.SerializeDeterministic(sanitized);
        var outDir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(outDir))
            Directory.CreateDirectory(outDir);
        File.WriteAllText(outputPath, serialized, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        if (json)
        {
            var res = new EngineResult
            {
                Success = true,
                ExitCode = 0,
                Operation = "sanitize-export",
                Environment = "local",
                RuntimeVerified = false,
                Evidence = new()
                {
                    ["inputPath"] = inputPath,
                    ["outputPath"] = outputPath,
                    ["strippedCount"] = stripped.Count
                },
                DurationMs = sw.ElapsedMilliseconds
            };
            Console.WriteLine(res.ToJson());
        }
        else
        {
            Console.WriteLine($"Sanitized snapshot -> {outputPath} ({stripped.Count} normalization(s))");
        }
        return 0;
    }

    env = Option("--env", "local");
    var flowFilter = Option("--flow", "");
    var schemaPath = single || cmd == "inspect-connection" ? Option("--schema", cmd == "inspect-connection" ? "schemas/connections.yaml" : "schemas/flows.yaml") : cli.FirstOrDefault();
    Check((single || connectionCommand || cmd is "inspect-solution" or "list-connections" or "check-dependencies" or "validate" or "connect" or "plan" or "diff" or "apply" or "verify" or "export") && cli.Count == (cmd is "connect" or "list-connections" or "list-connection-references" ? 0 : 1) && (!approve || cmd == "apply") && (flowFilter == "" || cmd is "validate" or "check-dependencies" or "plan" or "diff" or "apply" or "verify"), usage);
    Guid inspectId = default;
    var byId = (cmd is "inspect-flow" or "export-flow") && Guid.TryParseExact(cli[0], "D", out inspectId);
    var schema = connectionCommand || byId || cmd is "export" or "connect" or "inspect-solution" or "list-connections" ? null : Schema.Load(schemaPath!);
    var flows = schema?.Flows.Select(FlowTemplateEngine.Compile).ToList() ?? [];
    if (flowFilter != "")
    {
        flows = flows.Where(x => x.Flow.Name == flowFilter).ToList();
        Check(flows.Count == 1, "Unknown flow key");
    }

    if (cmd == "validate")
    {
        if (json)
        {
            var res = new EngineResult
            {
                Success = true,
                ExitCode = 0,
                Operation = "validate",
                Environment = env,
                RuntimeVerified = false,
                Dependencies = string.IsNullOrWhiteSpace(schema!.Solution.Name) ? [] : [$"solution:{schema.Solution.Name}"],
                Evidence = new()
                {
                    ["schemaPath"] = schemaPath,
                    ["solution"] = schema.Solution.Name,
                    ["schemaVersion"] = schema.Version,
                    ["flows"] = flows.Count,
                    ["connections"] = schema.Connections.Count,
                    ["connectionReferences"] = schema.ConnectionReferences.Count
                },
                DurationMs = sw.ElapsedMilliseconds
            };
            Console.WriteLine(res.ToJson());
        }
        else
        {
            Console.WriteLine($"Valid offline: {flows.Count} flow(s), {schema!.Connections.Count} connection(s), {schema.ConnectionReferences.Count} reference(s)");
        }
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
    var solution = schema?.Solution.Name ?? Key(connectionCommand || byId ? settings.Solution : cli[0]);
    Check(Guid.TryParse(settings.OrganizationId, out var expected) && expected == org && settings.Solution == solution, "BLOCKED check OrganizationId and Solution");
    var engine = new FlowEngine(api, solution, Guid.Parse(who["UserId"]!.ToString()));
    var scope = await engine.Inspect();
    if (!json)
        Console.WriteLine($"{solution} managed={scope.Managed} publisher={scope.Publisher} workflowComponents={scope.Workflows.Count}");
    if (cmd == "inspect-solution")
    {
        if (json)
        {
            var res = new EngineResult
            {
                Success = true,
                ExitCode = 0,
                Operation = "inspect-solution",
                Environment = env,
                RuntimeVerified = true,
                Dependencies = [$"solution:{solution}"],
                Evidence = new()
                {
                    ["solution"] = solution,
                    ["solutionId"] = scope.Id,
                    ["managed"] = scope.Managed,
                    ["publisher"] = scope.Publisher,
                    ["workflowComponents"] = scope.Workflows.Count
                },
                DurationMs = sw.ElapsedMilliseconds
            };
            Console.WriteLine(res.ToJson());
        }
        return 0;
    }
    var provider = new PacProvider(config, new PacRunner(config.PowerPlatform.PacPath, cancel.Token));
    if (cmd == "inspect-connection-reference")
    {
        Console.WriteLine(JsonSerializer.Serialize(await new ReferenceStore(api, config, scope).Inspect(cli[0])));
        return 0;
    }
    if (cmd == "list-connection-references")
    {
        await Diagnostics.Connections(api, scope, json);
        return 0;
    }
    if (cmd is "list-connections" or "inspect-connection")
    {
        var list = await provider.List();
        if (cmd == "inspect-connection")
        {
            var id = config.ConnectionProfiles.TryGetValue(cli[0], out var profile) ? profile.ConnectionId : cli[0];
            if (profile == null && File.Exists(schemaPath))
            {
                var declared = Schema.Load(schemaPath).Connections.SingleOrDefault(x => x.Name == cli[0]);
                if (declared != null)
                {
                    var existing = await new ConnectionPlanner(config, provider).Plan(declared, list);
                    id = existing.Id ?? throw new Block("MISSING connection");
                }
            }
            list = list.Where(x => x.Id == id).ToList();
            Check(list.Count == 1, "Missing or ambiguous connection ID or private profile");
        }
        Console.WriteLine(JsonSerializer.Serialize(list.Select(x => new { x.Id, x.Connector, x.Status })));
        return 0;
    }

    if (cmd is "inspect-flow" or "export-flow")
    {
        var flow = byId ? null : flows.Single().Flow;
        await engine.InspectFlow(scope, flow?.WorkflowId ?? inspectId, flow?.DisplayName, cmd == "export-flow");
        return 0;
    }

    if (schema?.Version == 2 && cmd != "disable")
    {
        var set = DependencySet.Select(schema, flows, flowFilter != "" || single);
        var code = await new Deployment(config, api, provider, scope, engine, cancel.Token)
            .Execute(cmd, set, flows, approve, rebind, json, expectOn);
        if (cmd != "enable" || code != 0) return code;
    }
    if (cmd == "check-dependencies")
    {
        foreach (var flow in flows)
        {
            await FlowTemplateRegistry.For(flow.Flow).Resolve(api, scope, flow.Flow);
            if (!json) Console.WriteLine($"{flow.Flow.Name} RESOLVED RUNTIME_UNVERIFIED");
        }

        if (json)
        {
            var res = new EngineResult
            {
                Success = true,
                ExitCode = 0,
                Operation = "check-dependencies",
                Environment = env,
                RuntimeVerified = false,
                Dependencies = [$"solution:{solution}"],
                Evidence = new()
                {
                    ["schemaPath"] = schemaPath,
                    ["solution"] = solution,
                    ["flows"] = flows.Select(f => new { name = f.Flow.Name, status = "RESOLVED RUNTIME_UNVERIFIED" }).ToList()
                },
                DurationMs = sw.ElapsedMilliseconds
            };
            Console.WriteLine(res.ToJson());
        }
        return 0;
    }

    if (cmd == "export")
    {
        await engine.Export(scope);
        if (json)
        {
            var res = new EngineResult
            {
                Success = true,
                ExitCode = 0,
                Operation = "export",
                Environment = env,
                RuntimeVerified = true,
                Dependencies = [$"solution:{solution}"],
                Evidence = new() { ["solution"] = solution, ["workflowComponents"] = scope.Workflows.Count },
                DurationMs = sw.ElapsedMilliseconds
            };
            Console.WriteLine(res.ToJson());
        }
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

    var exitCode = 0;
    if (lifecycle)
        await engine.SetState(plans.Single(), scope, cmd == "enable", config.Execution.AllowFlowActivation);
    else if (cmd == "apply")
        await engine.Apply(plans, scope, approve);
    else if (cmd == "verify")
        exitCode = plans.All(p => p.Status == "NO CHANGE" && p.State == (expectOn ? 1 : 0)) ? 0 : 2;
    else if (plans.Any(p => !p.CanApply(true)))
        exitCode = 2;

    if (json)
        Console.WriteLine(EngineResult.FromPlans(cmd, env, solution, plans, exitCode, cmd is "apply" or "enable" or "disable" or "verify", sw.ElapsedMilliseconds, schemaPath).ToJson());
    return exitCode;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled. Verify pending writes before retry");
    return 130;
}
catch (Block e)
{
    if (json)
        Console.WriteLine(new EngineResult { Success = false, ExitCode = 1, Operation = cmd, Environment = env, RuntimeVerified = false, Errors = [e.Message], DurationMs = sw.ElapsedMilliseconds }.ToJson());
    else
        Console.Error.WriteLine(e.Message);
}
catch (YamlDotNet.Core.YamlException e)
{
    var msg = $"Invalid YAML near line {e.Start.Line}";
    if (json)
        Console.WriteLine(new EngineResult { Success = false, ExitCode = 1, Operation = cmd, Environment = env, RuntimeVerified = false, Errors = [msg], DurationMs = sw.ElapsedMilliseconds }.ToJson());
    else
        Console.Error.WriteLine(msg);
}
catch (Exception e)
{
    var msg = $"BLOCKED {e.GetType().Name}. Check input, credentials and service availability.";
    if (json)
        Console.WriteLine(new EngineResult { Success = false, ExitCode = 1, Operation = cmd, Environment = env, RuntimeVerified = false, Errors = [msg], DurationMs = sw.ElapsedMilliseconds }.ToJson());
    else
        Console.Error.WriteLine(msg);
}

return 1;
