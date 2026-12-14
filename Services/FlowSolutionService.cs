namespace Allsetic.PowerAutomate;
public record Scope(Guid Id, Guid User, Guid Publisher, bool Managed, HashSet<Guid> Workflows);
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
        var refs = await api.Rows("connectionreferences", "connectionreferenceid,connectionid,connectorid,statecode", $"connectionreferencelogicalname eq '{Key(f.Logical)}'");
        Check(refs.Count == 1, refs.Count == 0 ? "BLOCKED MISSING add Connection Reference" : "BLOCKED AMBIGUOUS reference");
        var r = refs.Single();
        Check(r["statecode"]?.ToString() == "0" && !string.IsNullOrWhiteSpace(r["connectionid"]?.ToString()), "BLOCKED UNBOUND bind an active connection");
        Check(string.Equals(r["connectorid"]?.ToString(), FlowTemplateEngine.Connector, StringComparison.OrdinalIgnoreCase), "BLOCKED WRONG_CONNECTOR expected Microsoft Dataverse");
        var id = Guid.Parse(r["connectionreferenceid"]!.ToString());
        var links = await api.Rows("solutioncomponents", "objectid", $"_solutionid_value eq {scope.Id} and objectid eq {id}");
        Check(links.Count == 1, "BLOCKED WRONG_SOLUTION include Connection Reference in target solution");
        var tables = await api.Rows("EntityDefinitions", "LogicalName", $"EntitySetName eq '{Key(f.Parameters.EntityName)}'");
        Check(tables.Count == 1, "BLOCKED unknown entity set");
        var table = Key(tables.Single()["LogicalName"]!.ToString());
        foreach (var field in f.Parameters.Select.Split(','))
        {
            var fields = await api.Rows($"EntityDefinitions(LogicalName='{table}')/Attributes", "LogicalName,IsValidForRead", $"LogicalName eq '{Key(field)}'");
            Check(fields.Count == 1 && fields[0]["IsValidForRead"]?.GetValue<bool>() == true, "BLOCKED unknown or unreadable column");
        }

        foreach (var variable in f.EnvironmentVariables)
        {
            var result = await api.Get($"RetrieveEnvironmentVariableValue(DefinitionSchemaName='{Key(variable)}')");
            Check(!string.IsNullOrWhiteSpace(result["Value"]?.ToString()), "BLOCKED missing environment variable");
        }
    }
}
