using Allsetic.PowerAutomate;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Xunit;

public sealed class Flows
{
    [Fact]
    public void MultipleDefinitions()
    {
        var flows = Schema.Load("schemas/multiple.yaml").Flows.Select(FlowTemplateEngine.Compile).ToArray();
        Assert.Equal(2, flows.Length);
        Assert.NotEqual(flows[0].Flow.WorkflowId, flows[1].Flow.WorkflowId);
        Assert.NotEqual(FlowTemplateEngine.Hash(flows[0].Data), FlowTemplateEngine.Hash(flows[1].Data));
    }

    static Flows() => Directory.SetCurrentDirectory(Path.GetFullPath("../../../../../", AppContext.BaseDirectory));
    static Desired Sample() => FlowTemplateEngine.Compile(Schema.Load("schemas/flows.yaml").Flows.Single());
    [Fact]
    public void CompilesTypedPaths()
    {
        var d = Sample();
        Assert.Equal("accounts", FlowTemplateEngine.Inputs(d.Data)["entityName"]!.ToString());
        Assert.Contains(d.Flow.Logical, d.Data.ToJsonString());
        Assert.Contains("@parameters", d.Data.ToJsonString());
        d.Flow.Parameters.Top = 42;
        Assert.Equal(42, FlowTemplateEngine.Inputs(FlowTemplateEngine.Compile(d.Flow).Data)["$top"]!.GetValue<int>());
    }

    [Theory]
    [InlineData("ListAccounts", "invalid/key")]
    [InlineData("disabled", "enabled")]
    [InlineData("top: 1", "top: 0")]
    [InlineData("name: CaseFlow", "name: ../CaseFlow")]
    [InlineData("accounts", "bad-key")]
    [InlineData("dataverse:", "unknown:")]
    public void InvalidSchema(string old, string replacement)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, File.ReadAllText("schemas/flows.yaml").Replace(old, replacement));
            Assert.Throws<Block>(() => Schema.Load(path));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void RejectsUnknownOperation()
    {
        var f = Sample().Flow;
        f.Template = $"templates/{Guid.NewGuid():N}.json";
        try
        {
            File.WriteAllText(f.Template, File.ReadAllText("templates/list-rows.json").Replace("ListRecords", "DeleteRecord"));
            Assert.Throws<Block>(() => FlowTemplateEngine.Compile(f));
        }
        finally
        {
            File.Delete(f.Template);
        }
    }

    [Fact]
    public void SemanticHash()
    {
        string H(string s) => FlowTemplateEngine.Hash(JsonNode.Parse(s)!);
        Assert.Equal(H("""{"a":1,"b":2}"""), H("""{"b":2,"a":1}"""));
        Assert.NotEqual(H("[1,2]"), H("[2,1]"));
    }

    [Fact]
    public async Task RoundTripAndLifecycle()
    {
        var db = new Server();
        var engine = db.Engine();
        var d = Sample();
        var scope = await engine.Inspect();
        var p = await engine.Read(d, scope);
        Assert.Empty(db.Writes);
        Assert.Equal("CREATE", p.Status);
        await engine.Apply([p], scope, false);
        Assert.Single(db.Writes);
        Assert.DoesNotContain("statecode", db.Writes[0]);
        Assert.Equal("CaseFlow", db.Header);
        scope = await engine.Inspect();
        p = await engine.Read(d, scope);
        Assert.Equal("NO CHANGE", p.Status);
        Assert.Equal(0, p.State);
        await engine.Apply([p], scope, false);
        Assert.Single(db.Writes);
        await Assert.ThrowsAsync<Block>(() => engine.SetState(p, scope, true, false));
        await engine.SetState(p, scope, true, true);
        p = await engine.Read(d, scope);
        Assert.Equal(1, p.State);
        await engine.SetState(p, scope, false, false);
        Assert.Equal(3, db.Writes.Count);
        Assert.Equal("0", db.Row!["statecode"]!.ToString());
    }

    [Fact]
    public async Task CompatibleUpdateNeedsBothApprovals()
    {
        var db = new Server();
        var engine = db.Engine();
        var d = Sample();
        var s = await engine.Inspect();
        await engine.Apply([await engine.Read(d, s)], s, false);
        s = await engine.Inspect();
        d.Flow.Parameters.Top = 4;
        d = FlowTemplateEngine.Compile(d.Flow);
        Assert.Equal("BLOCKED", (await engine.Read(d, s)).Status);
        d.Flow.Deployment.AllowUpdate = true;
        var p = await engine.Read(d, s);
        Assert.Equal("UPDATE", p.Status);
        await Assert.ThrowsAsync<Block>(() => engine.Apply([p], s, false));
        Assert.Single(db.Writes);
        await engine.Apply([p], s, true);
        Assert.Equal(2, db.Writes.Count);
        Assert.DoesNotContain("statecode", db.Writes.Last());
        var changed = d.Data.DeepClone();
        changed["properties"]!["definition"]!["actions"]!["List_rows"]!["inputs"]!["authentication"] = "@different";
        db.Row!["clientdata"] = changed.ToJsonString();
        Assert.Equal("UNSUPPORTED UPDATE", (await engine.Read(d, s)).Status);
        Assert.Equal("CONFLICT", FlowDiffService.Compare(d, s, [db.Row, db.Row]).Status);
        Assert.Equal("CONFLICT", FlowDiffService.Compare(d, s with { Workflows = [] }, [db.Row]).Status);
        Assert.Equal("BLOCKED", FlowDiffService.Compare(d, s with { User = Guid.NewGuid() }, [db.Row]).Status);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("wrong")]
    [InlineData("unbound")]
    [InlineData("foreign")]
    public async Task RejectsInvalidReference(string mode)
    {
        var db = new Server
        {
            Mode = mode
        };
        var engine = db.Engine();
        var s = await engine.Inspect();
        await Assert.ThrowsAsync<Block>(() => engine.Read(Sample(), s));
        Assert.Empty(db.Writes);
    }

    [Fact]
    public async Task BatchBlockedBeforeWrite()
    {
        var db = new Server();
        var engine = db.Engine();
        var s = await engine.Inspect();
        var p = await engine.Read(Sample(), s);
        await Assert.ThrowsAsync<Block>(() => engine.Apply([p, p with { Status = "CONFLICT" }], s, true));
        Assert.Empty(db.Writes);
    }

    [Fact]
    public async Task ErrorDoesNotLeakBody()
    {
        var db = new Server
        {
            Mode = "deny"
        };
        var error = await Assert.ThrowsAsync<Block>(() => db.Engine().Inspect());
        Assert.DoesNotContain("secret-test-marker", error.Message);
    }

    [Fact]
    public async Task ConnectionAuthorizationErrorSurfacesSafeCodeWithoutLeakingBody()
    {
        var db = new Server
        {
            Mode = "conn-auth"
        };
        var error = await Assert.ThrowsAsync<Block>(() => db.Engine().Inspect());
        Assert.Contains("CONNECTION_AUTH_FAILED", error.Message);
        Assert.Contains("code=0x80040265", error.Message);
        Assert.DoesNotContain("secret-test-marker", error.Message);
    }

    [Fact]
    public async Task FailedPostconditionStopsApply()
    {
        var db = new Server
        {
            Mode = "active"
        };
        var engine = db.Engine();
        var s = await engine.Inspect();
        var p = await engine.Read(Sample(), s);
        await Assert.ThrowsAsync<Block>(() => engine.Apply([p], s, false));
        Assert.Single(db.Writes);
    }
}

sealed class Server : HttpMessageHandler
{
    readonly Guid user = Guid.NewGuid(), solution = Guid.NewGuid(), reference = Guid.NewGuid();
    public string Mode = "";
    public JsonNode? Row;
    public string? Header;
    public List<string> Writes = new();
    public FlowEngine Engine() => new(new DataverseApi(new HttpClient(this) { BaseAddress = new Uri("https://example.invalid/") }, delay: (_, _) => Task.CompletedTask), "CaseFlow", user);
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken cancel)
    {
        var url = Uri.UnescapeDataString(req.RequestUri!.PathAndQuery);
        HttpResponseMessage Reply(object data) => new(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(data, options: new System.Text.Json.JsonSerializerOptions())
        };
        HttpResponseMessage Rows(params object[] data) => Reply(new { value = data });
        if (Mode == "deny")
            return new(HttpStatusCode.Forbidden)
            {
                Content = new StringContent("secret-test-marker")
            };
        if (Mode == "conn-auth")
            return new(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("{\"error\":{\"code\":\"0x80040265\",\"message\":\"ConnectionAuthorizationFailed secret-test-marker\"}}")
            };
        if (req.Method != HttpMethod.Get)
        {
            var body = await req.Content!.ReadAsStringAsync(cancel);
            Writes.Add(body);
            var node = JsonNode.Parse(body)!;
            if (req.Method == HttpMethod.Post)
            {
                Assert.Equal("/workflows", url);
                Header = req.Headers.GetValues("MSCRM.SolutionUniqueName").Single();
                Assert.Equal(5, node["category"]!.GetValue<int>());
                Assert.Equal(1, node["type"]!.GetValue<int>());
                Assert.Equal("none", node["primaryentity"]!.ToString());
                Row = node;
                Row["statecode"] = Mode == "active" ? 1 : 0;
                Row["_ownerid_value"] = user.ToString();
                Row["ismanaged"] = false;
                Row["@odata.etag"] = "W/\"42\"";
                if (Mode == "lost")
                    throw new HttpRequestException();
            }
            else
            {
                Assert.Equal(HttpMethod.Patch, req.Method);
                Assert.Equal("W/\"42\"", req.Headers.IfMatch.Single().ToString());
                foreach (var field in node.AsObject())
                    Row![field.Key] = field.Value?.DeepClone();
            }

            return new(HttpStatusCode.NoContent);
        }

        if (url.StartsWith("/solutions?"))
            return Rows(new { solutionid = solution, ismanaged = false, _publisherid_value = user });
        if (url.StartsWith("/solutioncomponents?"))
        {
            if (url.Contains(reference.ToString()))
                return Mode == "foreign" ? Rows() : Rows(new { objectid = reference });
            return Row == null ? Rows() : Rows(new { objectid = Row["workflowid"], _solutionid_value = solution });
        }

        if (url.StartsWith("/workflows?"))
            return Row == null ? Rows() : Rows(Row);
        if (url.StartsWith("/connectionreferences?"))
            return Mode == "missing" ? Rows() : Rows(new { connectionreferenceid = reference, connectionid = Mode == "unbound" ? "" : "bound", connectorid = Mode == "wrong" ? "other" : FlowTemplateEngine.Connector, statecode = 0 });
        if (url.Contains("IsOptimisticConcurrencyEnabled"))
            return Reply(new { IsOptimisticConcurrencyEnabled = Mode != "unsupported" });
        if (url.Contains("RetrievePrincipalAccess"))
            return Reply(new { AccessRights = Mode == "readOnly" ? "ReadAccess" : "ReadAccess, WriteAccess" });
        if (url.StartsWith("/EntityDefinitions"))
            return Rows(new { LogicalName = "account", IsValidForRead = true });
        throw new Exception(url);
    }
}
