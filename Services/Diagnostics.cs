namespace Allsetic.PowerAutomate;
public static class Diagnostics
{
    public static async Task Connections(DataverseApi api, Scope scope)
    {
        var rows = await api.Rows("connectionreferences", "connectionreferenceid,connectionreferencelogicalname,connectorid,statecode,connectionid", "statecode eq 0 or statecode eq 1");
        foreach (var row in rows)
        {
            var id = Guid.Parse(row["connectionreferenceid"]!.ToString());
            var links = await api.Rows("solutioncomponents", "objectid", $"_solutionid_value eq {scope.Id} and objectid eq {id}");
            if (links.Count != 1)
                continue;
            var name = Key(row["connectionreferencelogicalname"]!.ToString());
            var status = row["statecode"]?.ToString() != "0" || string.IsNullOrWhiteSpace(row["connectionid"]?.ToString()) ? "UNBOUND" : string.Equals(row["connectorid"]?.ToString(), FlowTemplateEngine.Connector, StringComparison.OrdinalIgnoreCase) ? "RESOLVED RUNTIME_UNVERIFIED" : "WRONG_CONNECTOR";
            Console.WriteLine($"{name} {status}");
        }
    }

    public static string Json(IEnumerable<Plan> plans) => JsonSerializer.Serialize(plans.Select(p => new { flow = p.Desired.Flow.Name, id = p.Desired.Flow.WorkflowId, status = p.Status, detail = p.Detail, state = p.State, approval = p.Status == "UPDATE" ? "REQUIRES APPROVAL" : "NONE", hash = FlowTemplateEngine.Hash(p.Desired.Data) }));
}
