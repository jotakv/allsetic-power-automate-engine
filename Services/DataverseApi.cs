using System.Net.Http.Json;

namespace Allsetic.PowerAutomate;

public class DataverseApi(HttpClient http)
{
    public async Task<JsonNode> Get(string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,path);
        request.Headers.TryAddWithoutValidation("If-None-Match","null");
        using var response = await http.SendAsync(request);
        Success(response);
        return JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
    }

    static void Success(HttpResponseMessage r)
    {
        if (!r.IsSuccessStatusCode)
            throw new Block((int)r.StatusCode switch {
                412 => "CONFLICT record changed. Plan again",
                429 or 503 => "WAIT retry after throttling",
                401 or 403 => "BLOCKED check identity, roles and access",
                _ => $"BLOCKED Dataverse HTTP {(int)r.StatusCode}. Inspect environment and metadata"
            });
    }
    public async Task<List<JsonNode>> Rows(string set,string select,string filter)
    {
        var page = await Get($"{set}?$select={select}&$filter={Uri.EscapeDataString(filter)}");
        Check(page["@odata.nextLink"] == null,"BLOCKED partial query. Narrow solution scope");
        return page["value"]!.AsArray().Select(n=>n!).ToList();
    }

    public async Task Write(Guid id,object payload,string solution,string? etag)
    {
        using var request = new HttpRequestMessage(etag==null?HttpMethod.Post:HttpMethod.Patch,
            etag==null?"workflows":$"workflows({id})");
        request.Content = JsonContent.Create(payload);
        if(etag==null) request.Headers.Add("MSCRM.SolutionUniqueName",Key(solution));
        else request.Headers.IfMatch.ParseAdd(etag);
        using var response = await http.SendAsync(request);
        Success(response);
    }
}

public record Scope(Guid Id, Guid User, Guid Publisher, bool Managed, HashSet<Guid> Workflows);

public class FlowSolutionService(DataverseApi api)
{
    public async Task<Scope> Inspect(string name,Guid user)
    {
        var rows=await api.Rows("solutions","solutionid,ismanaged,_publisherid_value",$"uniquename eq '{Key(name)}'");
        Check(rows.Count==1 && name.ToLowerInvariant() is not ("active" or "default" or "basic"),"BLOCKED expected one custom solution");
        var row=rows.Single();
        var id=Guid.Parse(row["solutionid"]!.ToString());
        var members=await api.Rows("solutioncomponents","objectid",$"_solutionid_value eq {id} and componenttype eq 29");
        return new(id,user,Guid.Parse(row["_publisherid_value"]!.ToString()),row["ismanaged"]!.GetValue<bool>(),
            members.Select(n=>Guid.Parse(n["objectid"]!.ToString())).ToHashSet());
    }
}

public class ConnectionReferenceResolver(DataverseApi api)
{
    public async Task Resolve(Scope scope, Flow f)
    {
        var refs=await api.Rows("connectionreferences","connectionreferenceid,connectionid,connectorid,statecode",
            $"connectionreferencelogicalname eq '{Key(f.Logical)}'");
        Check(refs.Count==1,"BLOCKED add a unique Connection Reference to the solution");
        var r=refs.Single();
        Check(r["statecode"]?.ToString()=="0" && !string.IsNullOrWhiteSpace(r["connectionid"]?.ToString())
            && string.Equals(r["connectorid"]?.ToString(),FlowTemplateEngine.Connector,StringComparison.OrdinalIgnoreCase),
            "BLOCKED bind an active Microsoft Dataverse connection");
        var id=Guid.Parse(r["connectionreferenceid"]!.ToString());
        var links=await api.Rows("solutioncomponents","objectid",$"_solutionid_value eq {scope.Id} and objectid eq {id}");
        Check(links.Count==1,"BLOCKED include Connection Reference in target solution");
        var tables=await api.Rows("EntityDefinitions","LogicalName",$"EntitySetName eq '{Key(f.Parameters.EntityName)}'");
        Check(tables.Count==1,"BLOCKED unknown entity set");
        var table=Key(tables.Single()["LogicalName"]!.ToString());
        foreach(var field in f.Parameters.Select.Split(','))

        {
            var fields=await api.Rows($"EntityDefinitions(LogicalName='{table}')/Attributes","LogicalName,IsValidForRead",$"LogicalName eq '{Key(field)}'");
            Check(fields.Count==1 && fields[0]["IsValidForRead"]?.GetValue<bool>()==true,"BLOCKED unknown or unreadable column");
        }
        foreach(var variable in f.EnvironmentVariables)
        {
            var result=await api.Get($"RetrieveEnvironmentVariableValue(DefinitionSchemaName='{Key(variable)}')");
            Check(!string.IsNullOrWhiteSpace(result["Value"]?.ToString()),"BLOCKED missing environment variable");
        }
    }
}
