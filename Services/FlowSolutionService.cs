namespace Allsetic.PowerAutomate;
public record Scope(Guid Id, Guid User, Guid Publisher, bool Managed, HashSet<Guid> Workflows)
{
    public IReadOnlyDictionary<string,string> Pending { get; init; } = new Dictionary<string,string>();
}
public class FlowSolutionService(DataverseApi api)
{
    public async Task<Scope> Inspect(string name, Guid user)
    {
        var rows = await api.Rows("solutions", "solutionid,ismanaged,_publisherid_value", $"uniquename eq '{Key(name)}'");
        Check(rows.Count == 1 && name.ToLowerInvariant()is not ("active" or "default" or "basic"), "BLOCKED expected one custom solution");
        var row = rows.Single();
        var id = Guid.Parse(row["solutionid"]!.ToString());
        var members = await api.Rows("solutioncomponents", "objectid", $"_solutionid_value eq {id} and componenttype eq 29");
        return new(id, user, Guid.Parse(row["_publisherid_value"]!.ToString()), row["ismanaged"]!.GetValue<bool>(), members.Select(n => Guid.Parse(n["objectid"]!.ToString())).ToHashSet());
    }
}

public class ConnectionReferenceResolver(DataverseApi api)
{
    public async Task Resolve(Scope scope, Flow f)
    {
        await ResolveConnectionReference(scope, f.Logical, FlowTemplateEngine.Connector);
        await ResolveEntityColumns(f.Parameters.EntityName, f.Parameters.Select.Split(','));
        await ResolveEnvironmentVariables(f.EnvironmentVariables);
    }

    public async Task ResolveConnections(Scope scope, Flow f, IReadOnlyDictionary<string, string> requiredConnections)
    {
        foreach (var pair in requiredConnections)
            await ResolveConnectionReference(scope, f.ConnectionLogical(pair.Key), pair.Value);
    }

    public async Task ResolveConnectionReference(Scope scope, string logicalName, string expectedConnectorId)
    {
        if (scope.Pending.TryGetValue(logicalName, out var planned) && planned == expectedConnectorId) return;
        var refs = await api.Rows("connectionreferences", "connectionreferenceid,connectionid,connectorid,statecode", $"connectionreferencelogicalname eq '{Key(logicalName)}'");
        Check(refs.Count == 1, refs.Count == 0 ? "BLOCKED MISSING add Connection Reference" : "BLOCKED AMBIGUOUS reference");
        var r = refs.Single();
        Check(r["statecode"]?.ToString() == "0" && !string.IsNullOrWhiteSpace(r["connectionid"]?.ToString()), "BLOCKED UNBOUND bind an active connection");
        Check(string.Equals(r["connectorid"]?.ToString(), expectedConnectorId, StringComparison.OrdinalIgnoreCase), $"BLOCKED WRONG_CONNECTOR expected {expectedConnectorId}");
        var id = Guid.Parse(r["connectionreferenceid"]!.ToString());
        var links = await api.Rows("solutioncomponents", "objectid", $"_solutionid_value eq {scope.Id} and objectid eq {id}");
        Check(links.Count == 1, "BLOCKED WRONG_SOLUTION include Connection Reference in target solution");
    }

    public async Task<string> ResolveEntityColumns(string entitySetName, IEnumerable<string> columns, bool checkCreate = false, bool checkUpdate = false)
    {
        var tables = await api.Rows("EntityDefinitions", "LogicalName", $"EntitySetName eq '{Key(entitySetName)}'");
        Check(tables.Count == 1, "BLOCKED unknown entity set");
        var table = Key(tables.Single()["LogicalName"]!.ToString());
        var select = checkCreate || checkUpdate ? "LogicalName,IsValidForRead,IsValidForCreate,IsValidForUpdate" : "LogicalName,IsValidForRead";
        foreach (var field in columns)
        {
            var fields = await api.Rows($"EntityDefinitions(LogicalName='{table}')/Attributes", select, $"LogicalName eq '{Key(field)}'");
            Check(fields.Count == 1 && fields[0]["IsValidForRead"]?.GetValue<bool>() == true, "BLOCKED unknown or unreadable column");
            if (checkCreate)
                Check(fields[0]["IsValidForCreate"]?.GetValue<bool>() == true, "BLOCKED column not valid for create");
            if (checkUpdate)
                Check(fields[0]["IsValidForUpdate"]?.GetValue<bool>() == true, "BLOCKED column not valid for update");
        }

        return table;
    }

    public async Task ResolveAlternateKey(string entityLogicalName, string keyLogicalName)
    {
        var keys = await api.Rows($"EntityDefinitions(LogicalName='{Key(entityLogicalName)}')/Keys", "LogicalName,EntityKeyIndexStatus", $"LogicalName eq '{Key(keyLogicalName)}'");
        Check(keys.Count == 1 && string.Equals(keys[0]["EntityKeyIndexStatus"]?.ToString(), "Active", StringComparison.OrdinalIgnoreCase), $"BLOCKED MISSING or inactive alternate key '{keyLogicalName}'");
    }

    public async Task ResolveCustomApi(string uniqueName)
    {
        var apis = await api.Rows("customapis", "customapiid,uniquename,statecode,isprivate", $"uniquename eq '{Key(uniqueName)}' and statecode eq 0 and isprivate eq false");
        Check(apis.Count == 1, $"BLOCKED MISSING or private Custom API '{uniqueName}'");
    }

    public async Task ResolveEnvironmentVariables(IEnumerable<string> variables)
    {
        foreach (var variable in variables)
        {
            var result = await api.Get($"RetrieveEnvironmentVariableValue(DefinitionSchemaName='{Key(variable)}')");
            Check(!string.IsNullOrWhiteSpace(result["Value"]?.ToString()), "BLOCKED missing environment variable");
        }
    }
}
