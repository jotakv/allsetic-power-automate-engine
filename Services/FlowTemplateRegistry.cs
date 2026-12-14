namespace Allsetic.PowerAutomate;
public interface IFlowProfile
{
    void Bind(Flow flow, JsonNode template);
    Task Resolve(DataverseApi api, Scope scope, Flow flow);
    IEnumerable<string> PatchInputs(JsonNode deployed, JsonNode desired);
}

// Profiles are registered in code, never loaded as executable plugins from YAML.
public static class FlowTemplateRegistry
{
    static readonly Dictionary<string, IFlowProfile> Profiles = new()
    {
        ["dataverse-list-rows"] = new ListRowsProfile()
    };
    public static IFlowProfile For(Flow flow) => Profiles.TryGetValue(flow.Profile, out var profile) ? profile : throw new Block("Unsupported flow profile");
    public static void ValidateGraph(JsonNode data)
    {
        var definition = data["properties"]?["definition"];
        Check(definition?["triggers"] is JsonObject { Count: 1 } && definition["actions"] is JsonObject { Count: > 0 and <= 128 }, "Expected one trigger and 1-128 actions");
        var actions = definition!["actions"]!.AsObject();
        var visiting = new HashSet<string>();
        var complete = new HashSet<string>();
        void Visit(string name)
        {
            if (complete.Contains(name))
                return;
            Check(actions.ContainsKey(name) && visiting.Add(name), "Unknown or cyclic action dependency");
            Check(actions[name]?["runAfter"] is JsonObject, "Missing runAfter");
            foreach (var pair in actions[name]!["runAfter"]!.AsObject())
            {
                Check(pair.Value is JsonArray { Count: > 0 } states && states.All(x => x?.ToString()is "Succeeded" or "Failed" or "Skipped" or "TimedOut"), "Invalid runAfter status");
                Visit(pair.Key);
            }

            visiting.Remove(name);
            complete.Add(name);
        }

        foreach (var action in actions)
            Visit(action.Key);
    }
}

public sealed class ListRowsProfile : IFlowProfile
{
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
        using var stream = typeof(Flow).Assembly.GetManifestResourceStream("contract")!;
        var contract = JsonNode.Parse(stream)!;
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
