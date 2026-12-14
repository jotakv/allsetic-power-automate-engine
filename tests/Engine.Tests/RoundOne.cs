using Allsetic.PowerAutomate;
using System.Net;
using System.Text.Json.Nodes;
using Xunit;

public sealed class RoundOne
{
    [Theory]
    [InlineData("List_rows", "Succeeded")]
    [InlineData("Unknown", "Succeeded")]
    [InlineData("List_rows", "invalid")]
    public void InvalidGraph(string action, string status)
    {
        var data = Sample().Data;
        data["properties"]!["definition"]!["actions"]!["List_rows"]!["runAfter"]![action] = new JsonArray(status);
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateGraph(data));
    }

    static RoundOne() => Directory.SetCurrentDirectory(Path.GetFullPath("../../../../../", AppContext.BaseDirectory));
    static Desired Sample() => FlowTemplateEngine.Compile(Schema.Load("schemas/flows.yaml").Flows.Single());
    class Stub(Func<HttpRequestMessage, int, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken cancel)
        {
            cancel.ThrowIfCancellationRequested();
            return Task.FromResult(respond(req, ++Count));
        }

        public DataverseApi Api(CancellationToken token = default) => new(new HttpClient(this) { BaseAddress = new Uri("https://example.invalid/api/data/v9.2/") }, token, (_, _) => Task.CompletedTask);
    }

    static HttpResponseMessage Reply(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body)
    };
    [Theory]
    [InlineData(400, 1)]
    [InlineData(401, 1)]
    [InlineData(403, 1)]
    [InlineData(404, 1)]
    [InlineData(409, 1)]
    [InlineData(412, 1)]
    [InlineData(429, 4)]
    [InlineData(500, 4)]
    [InlineData(503, 4)]
    public async Task ReadErrors(int status, int calls)
    {
        var stub = new Stub((req, _) =>
        {
            Assert.Equal(HttpMethod.Get, req.Method);
            return new((HttpStatusCode)status)
            {
                Content = new StringContent("private-data")
            };
        });
        var error = await Assert.ThrowsAsync<Block>(() => stub.Api().Get("solutions"));
        Assert.Contains(status.ToString(), error.Message);
        Assert.DoesNotContain("private-data", error.Message);
        Assert.Equal(calls, stub.Count);
    }

    [Theory]
    [InlineData("https://wrong.invalid/api/data/v9.2/workflows")]
    [InlineData("http://example.invalid/api/data/v9.2/workflows")]
    [InlineData("https://example.invalid/api/data/v9.2/accounts")]
    [InlineData("https://example.invalid:8000/api/data/v9.2/workflows")]
    [InlineData("https://user@example.invalid/api/data/v9.2/workflows")]
    public async Task ForeignContinuation(string next)
    {
        var stub = new Stub((_, _) => Reply(new JsonObject { ["value"] = new JsonArray(), ["@odata.nextLink"] = next }.ToJsonString()));
        await Assert.ThrowsAsync<Block>(() => stub.Api().Rows("workflows", "name", "type eq 1"));
        Assert.Equal(1, stub.Count);
    }

    [Fact]
    public async Task TwoPages()
    {
        const string next = "https://example.invalid/api/data/v9.2/workflows?$skiptoken=%3Ca%20b%3E";
        var stub = new Stub((req, n) =>
        {
            if (n == 1)
                return Reply(new JsonObject { ["value"] = new JsonArray(1), ["@odata.nextLink"] = next }.ToJsonString());
            Assert.Equal(next, req.RequestUri!.AbsoluteUri);
            return Reply("""{"value":[2]}""");
        });
        var rows = await stub.Api().Rows("workflows", "name", "type eq 1");
        Assert.Equal(2, rows.Count);
    }

    [Fact]
    public async Task RetryAfter()
    {
        var stub = new Stub((_, n) =>
        {
            if (n > 1)
                return Reply("{}");
            var r = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            r.Headers.RetryAfter = new(TimeSpan.FromSeconds(60));
            return r;
        });
        await Assert.ThrowsAsync<Block>(() => stub.Api().Get("WhoAmI"));
        Assert.Equal(1, stub.Count);
    }

    [Fact]
    public async Task TimeoutBounded()
    {
        var stub = new Stub((_, _) => throw new TaskCanceledException());
        await Assert.ThrowsAsync<Block>(() => stub.Api().Get("WhoAmI"));
        Assert.Equal(4, stub.Count);
    }

    [Fact]
    public async Task CallerCancellation()
    {
        var stub = new Stub((_, _) => Reply("{}"));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => stub.Api(new CancellationToken(true)).Get("WhoAmI"));
        Assert.Equal(0, stub.Count);
    }

    [Fact]
    public async Task LostCreateDoesNotReplay()
    {
        var db = new Server
        {
            Mode = "lost"
        };
        var engine = db.Engine();
        var scope = await engine.Inspect();
        var d = Sample();
        await engine.Apply([await engine.Read(d, scope)], scope, false);
        Assert.Single(db.Writes);
        Assert.Equal("NO CHANGE", (await engine.Read(d, await engine.Inspect())).Status);
    }

    [Theory]
    [InlineData("unsupported")]
    [InlineData("readOnly")]
    [InlineData("stale")]
    [InlineData("managed")]
    public async Task ProtectExisting(string mode)
    {
        var db = new Server();
        var e = db.Engine();
        var s = await e.Inspect();
        var d = Sample();
        await e.Apply([await e.Read(d, s)], s, false);
        s = await e.Inspect();
        var plan = await e.Read(d, s);
        db.Mode = mode;
        if (mode == "stale")
            db.Row!["@odata.etag"] = "W/\"43\"";
        if (mode == "managed")
            db.Row!["ismanaged"] = true;
        await Assert.ThrowsAsync<Block>(() => e.SetState(plan, s, true, true));
        Assert.Single(db.Writes);
    }

    [Fact]
    public async Task RecoveryWithBrokenDependencies()
    {
        var db = new Server();
        var e = db.Engine();
        var s = await e.Inspect();
        var d = Sample();
        await e.Apply([await e.Read(d, s)], s, false);
        s = await e.Inspect();
        db.Row!["statecode"] = 1;
        db.Row["clientdata"] = "{}";
        db.Mode = "unbound";
        var p = await e.Read(d, s, true);
        Assert.False(p.CanApply(true));
        await Assert.ThrowsAsync<Block>(() => e.SetState(p, s, true, true));
        await e.SetState(p, s, false, false);
        await e.SetState(await e.Read(d, s, true), s, false, false);
        Assert.Equal(2, db.Writes.Count);
        Assert.DoesNotContain("clientdata", db.Writes.Last());
    }

    [Theory]
    [InlineData("Production", true, false, true)]
    [InlineData("Development", false, false, true)]
    [InlineData("Development", true, true, true)]
    [InlineData("Development", true, false, false)]
    public void GuardWrites(string type, bool writes, bool destructive, bool require)
    {
        var settings = new ExecutionSettings
        {
            EnvironmentType = type,
            AllowDevWrites = writes,
            AllowDestructiveChanges = destructive,
            RequireUpdateApproval = require
        };
        Assert.Throws<Block>(settings.AuthorizeWrite);
    }

    [Theory]
    [InlineData("http://org.crm.dynamics.com")]
    [InlineData("https://org.crm.dynamics.com/other")]
    [InlineData("https://org.crm.dynamics.com.evil.invalid")]
    [InlineData("https://user@org.crm.dynamics.com")]
    public async Task InvalidOrigin(string url)
    {
        var ex = await Assert.ThrowsAsync<Block>(() => DataverseConnection.Open(new() { EnvironmentUrl = url }));
        Assert.Contains("HTTPS", ex.Message);
    }

    [Theory]
    [InlineData("unsupported")]
    [InlineData("ClientSecret")]
    [InlineData("ROPC")]
    public async Task InvalidAuthentication(string mode)
    {
        await Assert.ThrowsAsync<Block>(() => DataverseConnection.Open(new() { EnvironmentUrl = "https://org.crm.dynamics.com", Authentication = new() { Mode = mode, TenantId = Guid.NewGuid().ToString(), ClientId = Guid.NewGuid().ToString() } }));
    }

    [Fact]
    public void SafeJson()
    {
        var d = Sample();
        d.Flow.Description = "private-data";
        var json = Diagnostics.Json([new(d, "UPDATE", "description", 0, "private-etag")]);
        Assert.Contains("REQUIRES APPROVAL", json);
        Assert.DoesNotContain("private", json);
        Assert.DoesNotContain("clientdata", json);
    }

    [Fact]
    public async Task ReadByGuidWithinSolution()
    {
        var db = new Server();
        var engine = db.Engine();
        var scope = await engine.Inspect();
        var d = Sample();
        await engine.Apply([await engine.Read(d, scope)], scope, false);
        scope = await engine.Inspect();
        await engine.InspectFlow(scope, d.Flow.WorkflowId, null, false);
        await Assert.ThrowsAsync<Block>(() => engine.InspectFlow(scope, Guid.NewGuid(), null, false));
        await Assert.ThrowsAsync<Block>(() => engine.InspectFlow(scope, d.Flow.WorkflowId, "another", false));
        Assert.Single(db.Writes);
    }

    [Fact]
    public async Task MinimalDescriptionPatch()
    {
        var db = new Server();
        var engine = db.Engine();
        var scope = await engine.Inspect();
        var d = Sample();
        await engine.Apply([await engine.Read(d, scope)], scope, false);
        scope = await engine.Inspect();
        d.Flow.Description = "Changed";
        d.Flow.Deployment.AllowUpdate = true;
        await engine.Apply([await engine.Read(d, scope)], scope, true);
        var body = JsonNode.Parse(db.Writes.Last())!.AsObject();
        Assert.Single(body);
        Assert.Equal("Changed", body["description"]!.ToString());
    }
}
