namespace Allsetic.PowerAutomate;

public sealed class Deployment(Settings settings, DataverseApi api, IConnectionProvider provider,
    Scope scope, FlowEngine engine, CancellationToken cancel = default, string stateRoot = ".allsetic-state")
{
    readonly ReferenceStore store = new(api, settings, scope);
    readonly ConnectionPlanner planner = new(settings, provider, stateRoot);

    public async Task<int> Execute(string command, DependencySet set, List<Desired> flows,
        bool updates = false, bool rebind = false, bool json = false, bool expectOn = false)
    {
        bool apply = command == "apply";
        if (apply)
        {
            settings.Execution.AuthorizeWrite();
            Check(!scope.Managed, "BLOCKED managed solution");
        }
        var inventory = set.Connections.Count == 0 ? [] : await provider.List();
        var connections = new Dictionary<string, ConnectionPlan>();
        foreach (var c in set.Connections)
            connections.Add(c.Name, await planner.Plan(c, inventory));
        var prefix = set.References.Count == 0 ? "" : await store.Prefix();
        var references = new List<RefPlan>();
        foreach (var r in set.References)
            references.Add(await store.Plan(r, connections[r.Connection].Id, prefix));

        // Only declared, preflighted writes may satisfy a future reference. All other checks still run.
        var planning = scope with
        {
            Pending = references.Where(x => x.Status != "NO CHANGE")
            .ToDictionary(x => x.Definition.LogicalName, x => ConnectorCatalog.ApiId(x.Definition.Connector))
        };
        var plans = new List<Plan>();
        foreach (var d in flows)
        {
            if (command == "check-dependencies" || command == "enable")
                await FlowTemplateRegistry.For(d.Flow).Resolve(api, planning, d.Flow);
            else plans.Add(await engine.Read(d, planning));
        }

        bool ready = connections.Values.All(x => x.Id != null) && references.All(x => x.Status == "NO CHANGE");
        if (json)
            Console.WriteLine(JsonSerializer.Serialize(new
            {
                connections = connections.Values.Select(x => new { name = x.Definition.Name, status = x.Status }),
                references = references.Select(x => new { logicalName = x.Definition.LogicalName, dependsOn = x.Definition.Connection, status = x.Status, detail = x.Detail }),
                flows = JsonNode.Parse(Diagnostics.Json(plans)),
                dependenciesReady = ready,
                runtime = "UNVERIFIED"
            }));
        else
        {
            foreach (var x in connections.Values) Console.WriteLine($"Connection {x.Definition.Name} {x.Status} RUNTIME_UNVERIFIED");
            foreach (var x in references) Console.WriteLine($"Reference {x.Definition.LogicalName} {x.Status} {x.Detail} depends on {x.Definition.Connection}");
            foreach (var p in plans) p.Print();
        }
        if (command is "check-dependencies" or "enable") return ready ? 0 : 2;
        if (command == "verify") return ready && plans.All(p => p.Status == "NO CHANGE" && p.State == (expectOn ? 1 : 0)) ? 0 : 2;
        if (!apply) return plans.All(p => p.CanApply(true)) ? 0 : 2;

        Check(rebind || references.All(p => p.Status != "REBIND"), "BLOCKED --approve-connection-rebind required");
        Check(updates || references.All(p => p.Detail != "metadata"), "BLOCKED --approve-updates required");
        if (plans.Count > 0) await engine.Preflight(plans, scope, updates);
        var ids = new Dictionary<string, string>();
        foreach (var p in connections.Values)
        {
            ids[p.Definition.Name] = await planner.Apply(p, cancel);
            Console.WriteLine($"Verified connection identity {p.Definition.Name}");
        }
        var fresh = await engine.Inspect();
        Check(fresh.Id == scope.Id && fresh.Publisher == scope.Publisher && !fresh.Managed, "CONFLICT solution changed");
        foreach (var p in references)
        {
            await store.Apply(p, ids[p.Definition.Connection], prefix, updates, rebind);
            Console.WriteLine($"Verified reference {p.Definition.LogicalName}");
        }
        if (plans.Count > 0)
        {
            // No pending dependencies on the write path. Recompile and re-read the whole batch.
            var confirmed = new List<Plan>();
            foreach (var p in plans)
            {
                var d = FlowTemplateEngine.Compile(p.Desired.Flow);
                Check(JsonNode.DeepEquals(d.Data, p.Desired.Data), "CONFLICT template changed");
                var read = await engine.Read(d, fresh);
                Check(read == (p with { Desired = d }), "CONFLICT flow changed before apply");
                confirmed.Add(read);
            }
            await engine.Apply(confirmed, fresh, updates);
        }
        return 0;
    }
}
