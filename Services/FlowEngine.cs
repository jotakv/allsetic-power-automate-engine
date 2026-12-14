namespace Allsetic.PowerAutomate;

public record Plan(Desired Desired,string Status,string Detail,int State=-1,string? Etag=null)
{
    public bool CanApply(bool approve) => Status is "CREATE" or "NO CHANGE" || (Status=="UPDATE" && approve);
    public void Print() => Console.WriteLine($"{Desired.Flow.Name} {Status} {Detail} state={State} hash={FlowTemplateEngine.Hash(Desired.Data)[..12]}");
}

public static class FlowDiffService
{
    public static Plan Compare(Desired d, Scope scope, List<JsonNode> rows)
    {
        var f=d.Flow;
        if(rows.Count==0)
        {
            if(scope.Workflows.Contains(f.WorkflowId)) return new(d,"WAIT","Solution member unavailable");
            return f.Deployment.AllowCreate && !scope.Managed ? new(d,"CREATE","draft") : new(d,"BLOCKED","creation forbidden");
        }
        if(rows.Count!=1 || !scope.Workflows.Contains(f.WorkflowId)) return new(d,"CONFLICT","ambiguous or outside solution");
        var r=rows.Single();
        if(Guid.Parse(r["workflowid"]!.ToString())!=f.WorkflowId || r["category"]?.ToString()!="5"
            || r["type"]?.ToString()!="1" || r["primaryentity"]?.ToString()!="none")
            return new(d,"CONFLICT","identity or process type mismatch");
        var state=r["statecode"]!.GetValue<int>();
        if(state is not (0 or 1) || string.IsNullOrEmpty(r["clientdata"]?.ToString())) return new(d,"WAIT","not ready",state);
        var actual=JsonNode.Parse(r["clientdata"]!.ToString(),documentOptions:new JsonDocumentOptions{AllowDuplicateProperties=false})!;
        var diffs=new List<string>();
        if(r["description"]?.ToString() != f.Description && !(r["description"]==null && f.Description=="")) diffs.Add("description");
        var tag=r["@odata.etag"]?.ToString();
        if(scope.Managed || r["ismanaged"]?.GetValue<bool>()!=false || !Guid.TryParse(r["_ownerid_value"]?.ToString(),out var owner)
            || owner!=scope.User || r["name"]?.ToString()!=f.DisplayName)
            return new(d,"BLOCKED","managed, owner or display name mismatch",state);
        if(!JsonNode.DeepEquals(actual,d.Data))
        {
            var current=actual["properties"]?["definition"]?["actions"]?["List_rows"]?["inputs"]?["parameters"];
            if(current is JsonObject)
            {
                foreach(var key in new[]{"$top","$select"})
                {
                    var value=FlowTemplateEngine.Inputs(d.Data)[key];
                    if(!JsonNode.DeepEquals(current[key],value) && current.AsObject().ContainsKey(key))
                    {
                        diffs.Add("actions.List_rows.inputs.parameters."+key);
                        current[key]=value!.DeepClone();
                    }
                }
            }
            if(!JsonNode.DeepEquals(actual,d.Data))
                {
                var a=actual["properties"];
                var b=d.Data["properties"];
                if(!JsonNode.DeepEquals(a?["connectionReferences"],b?["connectionReferences"])) diffs.Add("connectionReferences");
                foreach(var k in new[]{"triggers","actions","parameters"})
                    if(!JsonNode.DeepEquals(a?["definition"]?[k],b?["definition"]?[k])) diffs.Add("definition."+k);
                return new(d,"UNSUPPORTED UPDATE",string.Join(", ",diffs.Append("clientdata drift")),state);
                }
        }
        if(diffs.Count==0) return new(d,"NO CHANGE","definition matches",state,tag);
        var detail=string.Join(", ",diffs);
        if(state!=0 || !f.Deployment.AllowUpdate || string.IsNullOrEmpty(tag))
            return new(d,"BLOCKED",detail+" requires disabled flow, ETag and allowUpdate",state);
        return new(d,"UPDATE",detail,state,tag);
    }
}

public class FlowEngine(DataverseApi api,string solution, Guid user)
{
    const string Fields="workflowid,name,description,category,type,primaryentity,statecode,_ownerid_value,clientdata,ismanaged";
    public Task<Scope> Inspect() => new FlowSolutionService(api).Inspect(solution,user);

    public async Task<Plan> Read(Desired d,Scope scope)
    {
        var f=d.Flow;
        var rows=await api.Rows("workflows",Fields,
            $"workflowid eq {f.WorkflowId} or (category eq 5 and type eq 1 and name eq '{f.DisplayName.Replace("'","''")}')");
        var plan=FlowDiffService.Compare(d,scope,rows);
        if(plan.Status is "CREATE" or "UPDATE" or "NO CHANGE")
            await new ConnectionReferenceResolver(api).Resolve(scope,f);
        return plan;
    }

    async Task CheckAccess(Plan p,Scope scope)
    {
        var id=p.Desired.Flow.WorkflowId;
        Check(!string.IsNullOrEmpty(p.Etag),"BLOCKED missing ETag");
        var target=Uri.EscapeDataString(JsonSerializer.Serialize(new Dictionary<string,string>{{"@odata.id",$"workflows({id})"}}));
        var rights=await api.Get($"systemusers({user})/Microsoft.Dynamics.CRM.RetrievePrincipalAccess(Target=@p)?@p={target}");
        Check(rights["AccessRights"]?.ToString().Contains("WriteAccess")==true,"BLOCKED missing write access");
        var links=await api.Rows("solutioncomponents","_solutionid_value",$"objectid eq {id} and componenttype eq 29");
        var ids=links.Select(x=>Guid.Parse(x["_solutionid_value"]!.ToString())).ToHashSet();
        Check(ids.Contains(scope.Id),"CONFLICT missing membership");
        foreach(var other in ids.Where(x=>x!=scope.Id))
        {
            var s=await api.Get($"solutions({other})?$select=uniquename");
            Check(s["uniquename"]?.ToString().ToLowerInvariant() is "active" or "default","BLOCKED shared across solutions");
        }
        var meta=await api.Get("EntityDefinitions(LogicalName='workflow')?$select=IsOptimisticConcurrencyEnabled");
        Check(meta["IsOptimisticConcurrencyEnabled"]?.GetValue<bool>()==true,"BLOCKED workflow concurrency unsupported");
    }

    async Task VerifyAfter(Desired d,int state)
    {
        var result=await Read(d,await Inspect());
        result.Print();
        Check(result.Status=="NO CHANGE" && result.State==state,"WAIT postcondition not confirmed. Inspect before retry");
    }

    public async Task Apply(List<Plan> plans,Scope scope,bool approved)
    {
        Check(plans.Count>0 && plans.All(x=>x.CanApply(approved)),"BLOCKED review plan and --approve-updates");
        foreach(var p in plans.Where(x=>x.Status=="UPDATE")) await CheckAccess(p,scope);
        foreach(var p in plans.Where(x=>x.Status!="NO CHANGE"))
        {
            var d=p.Desired;
            var f=d.Flow;
            var fresh=await Inspect();
            Check(fresh.Id==scope.Id && await Read(d,fresh)==p,"CONFLICT re-plan before write");
            var clientdata=d.Data.ToJsonString();
            if(p.Status=="CREATE")
                await api.Write(f.WorkflowId,new {workflowid=f.WorkflowId,category=5,type=1,primaryentity="none",
                    name=f.DisplayName,description=f.Description,clientdata},solution,null);
            else
                await api.Write(f.WorkflowId,new {description=f.Description,clientdata},solution,p.Etag);
            await VerifyAfter(d,0);
        }
    }

    public async Task SetState(Plan p,Scope scope,bool enable,bool allowActivation)
    {
        Check(!enable || allowActivation,"BLOCKED activation policy");
        Check(p.Status=="NO CHANGE","BLOCKED resolve drift first");
        var state=enable?1:0;
        if(p.State==state) return;
        await CheckAccess(p,scope);
        var fresh=await Inspect();
        Check(fresh.Id==scope.Id && await Read(p.Desired,fresh)==p,"CONFLICT changed before transition");
        await api.Write(p.Desired.Flow.WorkflowId,new {statecode=state,statuscode=state+1},solution,p.Etag);
        await VerifyAfter(p.Desired,state);
    }

    public async Task Export(Scope scope)
    {
        var result=new List<JsonNode>();
        foreach(var id in scope.Workflows)
        {
            var rows=await api.Rows("workflows",Fields,$"workflowid eq {id} and category eq 5 and type eq 1");
            foreach(var row in rows)
            {
                Check(!string.IsNullOrEmpty(row["clientdata"]?.ToString()),"BLOCKED missing definition");
                result.Add(row);
            }
        }
        Directory.CreateDirectory("exports");
        var path=$"exports/{Key(solution)}-{Guid.NewGuid():N}.json";
        await using var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
        await JsonSerializer.SerializeAsync(file,result);
        Console.WriteLine($"Private snapshot of {result.Count} visible definitions in {path}");
    }
}
