using Allsetic.PowerAutomate;

try
{
    var cli=args.ToList();
    const string usage="connect | validate/plan/diff/apply/verify <yaml> | enable/disable <name> [--schema path] | export <solution> [--env alias] [--approve-updates for apply]";
    Check(cli.Count>0,usage);
    var cmd=cli[0];
    cli.RemoveAt(0);
    var lifecycle=cmd is "enable" or "disable";
    var approve=cli.Remove("--approve-updates");
    var expectOn=cli.Remove("--expect-enabled");
    Check(!expectOn || cmd=="verify",usage);
    string Option(string name,string fallback)
    {
        var i=cli.IndexOf(name);
        if(i<0) return fallback;
        Check(i+1<cli.Count && !cli[i+1].StartsWith("--"),usage);
        var value=cli[i+1];
        cli.RemoveRange(i,2);
        return value;
    }
    var env=Option("--env","local");
    var schemaPath=lifecycle?Option("--schema","schemas/flows.yaml"):cli.FirstOrDefault();
    Check((lifecycle || cmd is "validate" or "connect" or "plan" or "diff" or "apply" or "verify" or "export")
        && cli.Count==(cmd=="connect"?0:1) && (!approve || cmd=="apply"),usage);
    var schema=cmd is "export" or "connect"?null:Schema.Load(schemaPath!);
    var flows=schema?.Flows.Select(FlowTemplateEngine.Compile).ToList() ?? [];
    if(cmd=="validate")
    {
        Console.WriteLine($"Valid offline: {flows.Count} flow(s)");
        return 0;
    }
    if(lifecycle)
    {
        flows=flows.Where(x=>x.Flow.Name==cli[0]).ToList();
        Check(flows.Count==1,"Unknown flow key");
    }
    var config=Settings.Load(env);
    var settings=config.Dataverse;
    if(lifecycle || cmd=="apply") Check(config.Execution.AllowDevWrites,"BLOCKED DEV writes disabled");
    using var http=await DataverseConnection.Open(settings);
    var api=new DataverseApi(http);
    var who=await api.Get("WhoAmI");
    var org=Guid.Parse(who["OrganizationId"]!.ToString());
    Console.WriteLine($"{http.BaseAddress!.Host} organization {org}");
    if(cmd=="connect") return 0;
    var solution=schema?.Solution.Name ?? Key(cli[0]);
    Check(Guid.TryParse(settings.OrganizationId,out var expected) && expected==org && settings.Solution==solution,
        "BLOCKED check OrganizationId and Solution");
    var engine=new FlowEngine(api,solution,Guid.Parse(who["UserId"]!.ToString()));
    var scope=await engine.Inspect();
    Console.WriteLine($"{solution} managed={scope.Managed} publisher={scope.Publisher}");
    if(cmd=="export") { await engine.Export(scope); return 0; }
    var plans=new List<Plan>();
    foreach(var d in flows)
    {
        try { plans.Add(await engine.Read(d,scope)); }
        catch(Block e) { plans.Add(new(d,"BLOCKED",e.Message)); }
        plans[^1].Print();
    }
    if(lifecycle) await engine.SetState(plans.Single(),scope,cmd=="enable",config.Execution.AllowFlowActivation);
    else if(cmd=="apply") await engine.Apply(plans,scope,approve);
    else if(cmd=="verify") return plans.All(p=>p.Status=="NO CHANGE" && p.State==(expectOn?1:0))?0:2;
    else if(plans.Any(p=>!p.CanApply(true))) return 2;
    return 0;
}
catch(Block e) { Console.Error.WriteLine(e.Message); }
catch(YamlDotNet.Core.YamlException e) { Console.Error.WriteLine($"Invalid YAML near line {e.Start.Line}"); }
catch(Exception e) { Console.Error.WriteLine($"BLOCKED {e.GetType().Name}. Check input, credentials and service availability."); }
return 1;
