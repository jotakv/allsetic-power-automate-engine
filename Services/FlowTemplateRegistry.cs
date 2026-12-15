using System.Collections.Concurrent;

namespace Allsetic.PowerAutomate;
public interface IFlowProfile
{
    string ExpectedType { get; }
    IReadOnlyDictionary<string, string> RequiredConnections { get; }
    void ValidateSchema(Flow flow);
    void Bind(Flow flow, JsonNode template);
    Task Resolve(DataverseApi api, Scope scope, Flow flow);
    IEnumerable<string> PatchInputs(JsonNode deployed, JsonNode desired);
}

// Profiles are registered in code, never loaded as executable plugins from YAML.
public static class FlowTemplateRegistry
{
    const int MaxDepth = 8;
    const int MaxActions = 128;
    static readonly ConcurrentDictionary<string, IFlowProfile> Profiles = new(StringComparer.Ordinal)
    {
        ["dataverse-list-rows"] = new ListRowsProfile(),
        ["caseflow-automated-dataverse"] = new CaseFlowAutomatedProfile(includeOffice365: false),
        ["caseflow-automated-notify"] = new CaseFlowAutomatedProfile(includeOffice365: true)
    };

    public static IFlowProfile For(Flow flow) => Profiles.TryGetValue(flow.Profile, out var profile) ? profile : throw new Block("Unsupported flow profile");

    internal static IDisposable RegisterForTest(string name, IFlowProfile profile)
    {
        Check(Profiles.TryAdd(name, profile), $"Profile '{name}' is already registered");
        return new TestRegistration(name);
    }

    sealed class TestRegistration(string name) : IDisposable
    {
        public void Dispose() => Profiles.TryRemove(name, out _);
    }

    public static void ValidateGraph(JsonNode data)
    {
        var definition = data["properties"]?["definition"];
        Check(definition?["triggers"] is JsonObject { Count: 1 } && definition["actions"] is JsonObject { Count: > 0 }, "Expected one trigger and 1-128 actions");
        var total = 0;
        ValidateActions(definition!["actions"]!.AsObject(), 0, ref total, allowEmpty: false);
    }

    static void ValidateActions(JsonObject actions, int depth, ref int total, bool allowEmpty)
    {
        Check(depth <= MaxDepth, $"Exceeded maximum nested action depth ({MaxDepth})");
        if (actions.Count == 0)
        {
            Check(allowEmpty, "Expected at least one action in container");
            return;
        }

        total += actions.Count;
        Check(total <= MaxActions, $"Expected 1-{MaxActions} actions");
        var visiting = new HashSet<string>();
        var complete = new HashSet<string>();
        void Visit(string name)
        {
            if (complete.Contains(name))
                return;
            Check(actions.ContainsKey(name) && visiting.Add(name), "Unknown or cyclic action dependency");
            var action = actions[name] as JsonObject;
            Check(action != null && action["runAfter"] is JsonObject, "Missing runAfter");
            foreach (var pair in action!["runAfter"]!.AsObject())
            {
                Check(pair.Value is JsonArray { Count: > 0 } states && states.All(x => x?.ToString()is "Succeeded" or "Failed" or "Skipped" or "TimedOut"), "Invalid runAfter status");
                Visit(pair.Key);
            }

            visiting.Remove(name);
            complete.Add(name);
        }

        foreach (var pair in actions)
            Visit(pair.Key);
        foreach (var pair in actions)
        {
            var action = pair.Value!.AsObject();
            var type = action["type"]?.ToString();
            if (type is "Scope" or "Foreach" or "Until")
            {
                var nested = action["actions"] as JsonObject;
                Check(nested != null, $"Expected nested actions in {type}");
                ValidateActions(nested!, depth + 1, ref total, allowEmpty: false);
            }
            else if (type == "If")
            {
                var thenActions = action["actions"] as JsonObject;
                Check(thenActions != null, "Expected actions in If");
                ValidateActions(thenActions!, depth + 1, ref total, allowEmpty: false);
                if (action.ContainsKey("else"))
                {
                    var elseActions = (action["else"] as JsonObject)?["actions"] as JsonObject;
                    Check(elseActions != null, "Invalid else block in If");
                    ValidateActions(elseActions!, depth + 1, ref total, allowEmpty: true);
                }
            }
            else if (type == "Switch")
            {
                var cases = action["cases"] as JsonObject;
                Check(cases is { Count: > 0 }, "Expected cases in Switch");
                foreach (var c in cases!)
                {
                    var caseActions = (c.Value as JsonObject)?["actions"] as JsonObject;
                    Check(caseActions != null, "Invalid case block in Switch");
                    ValidateActions(caseActions!, depth + 1, ref total, allowEmpty: false);
                }

                if (action.ContainsKey("default"))
                {
                    var defActions = (action["default"] as JsonObject)?["actions"] as JsonObject;
                    Check(defActions != null, "Invalid default block in Switch");
                    ValidateActions(defActions!, depth + 1, ref total, allowEmpty: true);
                }
            }
        }
    }

    public static void ValidateResilienceScopes(JsonNode data)
    {
        var actions = data["properties"]?["definition"]?["actions"] as JsonObject;
        Check(actions != null, "Missing definition actions");
        foreach (var scopeName in new[] { "Scope_Try", "Scope_Catch", "Scope_Finally" })
            Check(actions![scopeName] is JsonObject s && s["type"]?.ToString() == "Scope", $"Missing resilience scope '{scopeName}'");
        var catchAfter = actions!["Scope_Catch"]!["runAfter"]?["Scope_Try"] as JsonArray;
        Check(catchAfter != null, "Scope_Catch must runAfter Scope_Try");
        var catchStates = catchAfter!.Select(x => x?.ToString()).ToHashSet();
        Check(catchStates.Contains("Failed") && catchStates.Contains("TimedOut") && !catchStates.Contains("Succeeded"), "Scope_Catch must handle Failed and TimedOut only");
        var finallyAfter = actions["Scope_Finally"]!["runAfter"]?["Scope_Catch"] as JsonArray;
        Check(finallyAfter != null, "Scope_Finally must runAfter Scope_Catch");
        var finallyStates = finallyAfter!.Select(x => x?.ToString()).ToHashSet();
        Check(new[] { "Succeeded", "Failed", "Skipped", "TimedOut" }.All(finallyStates.Contains), "Scope_Finally must run for all Scope_Catch outcomes");
    }
}

public sealed class ListRowsProfile : IFlowProfile
{
    static readonly IReadOnlyDictionary<string, string> Connections = new Dictionary<string, string>
    {
        ["dataverse"] = FlowTemplateEngine.Connector
    };

    public string ExpectedType => "instant";
    public IReadOnlyDictionary<string, string> RequiredConnections => Connections;

    public void ValidateSchema(Flow flow)
    {
        var p = flow.Parameters;
        Check(p.TriggerEntity == "" && p.TriggerFilterAttributes == "" && p.TriggerFilterExpression == "" && p.CustomApiName == "" && p.TemplateCode == "", "Unsupported automated parameters for dataverse-list-rows");
    }

    public Task Resolve(DataverseApi api, Scope scope, Flow flow) => new ConnectionReferenceResolver(api).Resolve(scope, flow);
    public IEnumerable<string> PatchInputs(JsonNode deployed, JsonNode desired)
    {
        var current = deployed["properties"]?["definition"]?["actions"]?["List_rows"]?["inputs"]?["parameters"];
        if (current is not JsonObject fields)
            yield break;
        foreach (var key in new[]
        {
            "$top",
            "$select"
        }

        )
        {
            var value = FlowTemplateEngine.Inputs(desired)[key];
            if (fields.ContainsKey(key) && !JsonNode.DeepEquals(fields[key], value))
            {
                fields[key] = value!.DeepClone();
                yield return "actions.List_rows.inputs.parameters." + key;
            }
        }
    }

    public void Bind(Flow f, JsonNode data)
    {
        var contract = FlowTemplateEngine.LoadContract("contract");
        Check(data["properties"]?["definition"]?["actions"]?["List_rows"]?["inputs"]?["parameters"] is JsonObject, "Unsupported template structure");
        var p = FlowTemplateEngine.Inputs(data);
        var defaults = FlowTemplateEngine.Inputs(contract);
        var entity = Key(p["entityName"]!.GetValue<string>());
        var select = p["$select"]!.GetValue<string>();
        foreach (var field in select.Split(','))
            Key(field);
        int top = p["$top"]!.GetValue<int>();
        Check(top is >= 1 and <= 5000, "Invalid template top");
        foreach (var k in new[]
        {
            "entityName",
            "$select",
            "$top"
        }

        )
            defaults[k] = p[k]!.DeepClone();
        Check(JsonNode.DeepEquals(data, contract), "Unsupported trigger, action or template. Use the reviewed ListRecords contract");
        if (f.Parameters.EntityName == "")
            f.Parameters.EntityName = entity;
        if (f.Parameters.Select == "")
            f.Parameters.Select = select;
        f.Parameters.Top ??= top;
        p["entityName"] = f.Parameters.EntityName;
        p["$select"] = f.Parameters.Select;
        p["$top"] = f.Parameters.Top;
        data["properties"]!["connectionReferences"]![FlowTemplateEngine.Api]!["connection"]!["connectionReferenceLogicalName"] = f.Logical;
    }
}
