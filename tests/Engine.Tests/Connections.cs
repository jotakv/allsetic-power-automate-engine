using Allsetic.PowerAutomate;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

public sealed class Connections : IDisposable
{
    static Connections() => Directory.SetCurrentDirectory(Path.GetFullPath("../../../../../", AppContext.BaseDirectory));
    const string Id = "opaque-dv-id";
    const string SchemaFile = "schemas/flows-with-connections.yaml";
    readonly string state = Directory.CreateTempSubdirectory().FullName;
    readonly string secretKey = "ALLSETIC_RUNTIME_TEST_" + Guid.NewGuid().ToString("N").ToUpperInvariant();
    readonly FakeServer db = new();
    readonly FakeProvider provider = new();
    readonly Settings cfg = new()
    {
        Dataverse = new() { OrganizationId = Guid.NewGuid().ToString(), Solution = "CaseFlow" },
        PowerPlatform = new() { EnvironmentId = Guid.NewGuid().ToString(), PacIdentity = "test@example.invalid" },
        Execution = new() { EnvironmentType = "Development", AllowDevWrites = true, AllowConnectionReferenceCreation = true },
        ConnectionProfiles = new() { ["dataverse-main"] = new() { Connector = FlowTemplateEngine.Api, ConnectionId = Id } }
    };

    public Connections()
    {
        Environment.SetEnvironmentVariable(secretKey, "test-marker");
        cfg.CredentialProfiles["dataverse-runtime"] = new()
        {
            Authentication = "ServicePrincipal",
            ClientId = Guid.NewGuid().ToString(),
            TenantId = Guid.NewGuid().ToString(),
            ClientSecretEnvironmentVariable = secretKey
        };
    }
    public void Dispose()
    {
        Environment.SetEnvironmentVariable(secretKey, null);
        Directory.Delete(state, true);
    }

    sealed class FakeProvider : IConnectionProvider
    {
        public List<RuntimeConnection> Items = [new(Id, FlowTemplateEngine.Api, "dv", "Connected")];
        public int Created;
        public Task<List<RuntimeConnection>> List() => Task.FromResult(Items.ToList());
        public Task CheckCreation() => Task.CompletedTask;
        public Task Create(ConnectionDefinition c, CredentialProfile credentials)
        {
            Created++;
            Items.Add(new(Id, c.Connector, c.DisplayName, "Connected"));
            return Task.CompletedTask;
        }
    }

    sealed class FakeServer : HttpMessageHandler
    {
        public readonly Guid User = Guid.NewGuid(), Solution = Guid.NewGuid();
        public string Mode = "";
        public JsonNode? Reference;
        public List<JsonNode> Workflows = [];
        public List<string> Writes = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken cancel)
        {
            var url = Uri.UnescapeDataString(req.RequestUri!.PathAndQuery);
            HttpResponseMessage Reply(object data) => new(HttpStatusCode.OK) { Content = JsonContent.Create(data, options: new JsonSerializerOptions()) };
            HttpResponseMessage Rows(params object[] rows) => Reply(new { value = rows });
            if (req.Method == HttpMethod.Post)
            {
                Assert.Equal("CaseFlow", req.Headers.GetValues("MSCRM.SolutionUniqueName").Single());
                var row = JsonNode.Parse(await req.Content!.ReadAsStringAsync(cancel))!;
                Writes.Add(url);
                if (url == "/connectionreferences")
                {
                    Assert.Null(Reference);
                    Assert.Equal("al_caseflowdataverse", row["connectionreferencelogicalname"]!.ToString());
                    Assert.Equal(FlowTemplateEngine.Connector, row["connectorid"]!.ToString());
                    Assert.Equal(Id, row["connectionid"]!.ToString());
                    Assert.Null(row["statecode"]);
                    Reference = row;
                }
                else
                {
                    Assert.Equal("/workflows", url);
                    Assert.NotNull(Reference);
                    Assert.Contains("al_caseflowdataverse", row["clientdata"]!.ToString());
                    Workflows.Add(row);
                }
                row["statecode"] = 0;
                row["_ownerid_value"] = User.ToString();
                row["ismanaged"] = false;
                row["@odata.etag"] = "W/\"34\"";
                if (Mode == "lost") throw new HttpRequestException();
                return new(HttpStatusCode.NoContent);
            }
            if (req.Method == HttpMethod.Patch)
            {
                Assert.Equal("/connectionreferences(" + Reference!["connectionreferenceid"] + ")", url);
                Assert.Equal("W/\"34\"", req.Headers.IfMatch.Single().ToString());
                Writes.Add(url);
                var body = JsonNode.Parse(await req.Content!.ReadAsStringAsync(cancel))!.AsObject();
                Assert.Null(body["connectorid"]);
                foreach (var field in body) Reference[field.Key] = field.Value?.DeepClone();
                return new(HttpStatusCode.NoContent);
            }
            Assert.Equal(HttpMethod.Get, req.Method);
            if (url.StartsWith("/publishers(")) return Reply(new { customizationprefix = Mode == "prefix" ? "no" : "al" });
            if (url.StartsWith("/solutions?")) return Rows(new { solutionid = Solution, ismanaged = Mode == "managed", _publisherid_value = User });
            if (url.StartsWith("/connectionreferences?"))
            {
                Assert.Contains("connectionreferencelogicalname eq 'al_caseflowdataverse'", url);
                return Reference == null ? Rows() : Mode == "duplicate" ? Rows(Reference, Reference) : Rows(Reference);
            }
            if (url.StartsWith("/solutioncomponents?"))
            {
                if (url.Contains("componenttype eq 29")) return Rows(Workflows.Select(x => (object)new { objectid = x["workflowid"] }).ToArray());
                Assert.Contains(Reference!["connectionreferenceid"]!.ToString(), url);
                return Mode == "foreign" ? Rows() : Rows(new { _solutionid_value = Solution, componenttype = 87654 });
            }
            if (url.StartsWith("/workflows?")) return Rows(Workflows.Where(x => url.Contains(x["workflowid"]!.ToString())).Cast<object>().ToArray());
            if (url.Contains("RetrievePrincipalAccess")) return Reply(new { AccessRights = Mode == "denied" ? "ReadAccess" : "ReadAccess, WriteAccess" });
            if (url.Contains("IsOptimisticConcurrencyEnabled")) return Reply(new { IsOptimisticConcurrencyEnabled = Mode != "unsupported" });
            if (url.StartsWith("/RetrieveDependentComponents"))
            {
                Assert.Contains("ComponentType=87654", url);
                return Mode == "impact" ? Rows(new { dependentcomponentobjectid = Guid.NewGuid() }) : Rows();
            }
            if (url.StartsWith("/EntityDefinitions")) return Mode == "table" ? Rows() : Rows(new { LogicalName = "account", IsValidForRead = true });
            throw new Exception(url);
        }
    }

    async Task<int> Run(string command, Schema? s = null, bool updates = false, bool rebind = false)
    {
        s ??= Schema.Load(SchemaFile);
        var flows = s.Flows.Select(FlowTemplateEngine.Compile).ToList();
        var api = new DataverseApi(new HttpClient(db) { BaseAddress = new Uri("https://example.invalid/") }, delay: (_, _) => Task.CompletedTask);
        var engine = new FlowEngine(api, "CaseFlow", db.User);
        return await new Deployment(cfg, api, provider, await engine.Inspect(), engine, stateRoot: state)
            .Execute(command, DependencySet.Select(s, flows, false), flows, updates, rebind, true);
    }

    [Theory]
    [InlineData("plan", 0)]
    [InlineData("diff", 0)]
    [InlineData("verify", 2)]
    [InlineData("check-dependencies", 2)]
    public async Task ReadOnly(string cmd, int code)
    {
        Assert.Equal(code, await Run(cmd));
        Assert.Empty(db.Writes);
    }

    [Theory]
    [InlineData("lost")]
    [InlineData("normal")]
    public async Task FullCycle(string mode)
    {
        db.Mode = mode;
        Assert.Equal(0, await Run("apply"));
        Assert.Equal(0, await Run("verify"));
        Assert.Equal(0, await Run("apply"));
        Assert.Equal(new[] { "/connectionreferences", "/workflows" }, db.Writes);
        Assert.Equal(0, provider.Created);
    }

    [Fact]
    public async Task CreatesConnectionOnce()
    {
        cfg.Execution.AllowConnectionCreation = true;
        provider.Items.Clear();
        var schema = Schema.Load("schemas/service-principal.yaml");
        await Run("plan", schema);
        Assert.Equal(0, provider.Created);
        await Run("apply", schema);
        await Run("apply", schema);
        Assert.Equal(1, provider.Created);
        Assert.Equal(2, db.Writes.Count);
    }

    [Fact]
    public async Task ReferenceOnly()
    {
        var schema = Schema.Load("schemas/connections.yaml");
        await Run("apply", schema);
        Assert.Equal(0, await Run("verify", schema));
        Assert.Single(db.Writes);
    }

    [Fact]
    public async Task SharedBetweenThree()
    {
        var schema = Schema.Load(SchemaFile);
        foreach (var name in new[] { "Second", "Third" })
        {
            var f = Schema.Load(SchemaFile).Flows.Single();
            f.Name = f.DisplayName = name;
            f.Id = Guid.NewGuid().ToString();
            schema.Flows.Add(f);
        }
        await Run("apply", schema);
        await Run("apply", schema);
        Assert.Single(db.Writes, x => x == "/connectionreferences");
        Assert.Equal(3, db.Workflows.Count);
    }

    [Theory]
    [InlineData("managed")]
    [InlineData("prefix")]
    [InlineData("table")]
    [InlineData("policy")]
    [InlineData("profile")]
    [InlineData("missing")]
    [InlineData("ambiguous")]
    [InlineData("connector")]
    [InlineData("status")]
    [InlineData("consent")]
    public async Task BlockBeforeWrites(string mode)
    {
        db.Mode = mode;
        var s = Schema.Load(SchemaFile);
        switch (mode)
        {
            case "policy": cfg.Execution.AllowConnectionReferenceCreation = false; break;
            case "profile": cfg.ConnectionProfiles.Clear(); break;
            case "missing": provider.Items.Clear(); break;
            case "ambiguous": provider.Items.Add(provider.Items[0]); break;
            case "connector": provider.Items[0] = provider.Items[0] with { Connector = "other" }; break;
            case "status": provider.Items[0] = provider.Items[0] with { Status = "Error" }; break;
            case "consent": s.Connections[0].Authentication = "Interactive"; break;
        }
        await Assert.ThrowsAsync<Block>(() => Run("apply", s));
        Assert.Empty(db.Writes);
    }

    [Theory]
    [InlineData("foreign")]
    [InlineData("duplicate")]
    [InlineData("managed")]
    [InlineData("owner")]
    [InlineData("impact")]
    [InlineData("unsupported")]
    [InlineData("denied")]
    [InlineData("approval")]
    [InlineData("wrong")]
    [InlineData("inactive")]
    [InlineData("allowed")]
    public async Task Rebinding(string mode)
    {
        var s = Schema.Load("schemas/connections.yaml");
        await Run("apply", s);
        db.Mode = mode;
        var row = db.Reference!;
        row["connectionid"] = "old";
        cfg.Execution.AllowConnectionRebinding = s.ConnectionReferences[0].Deployment.AllowRebind = true;
        if (mode == "owner") row["_ownerid_value"] = Guid.NewGuid().ToString();
        if (mode == "managed") { db.Mode = ""; row["ismanaged"] = true; }
        if (mode == "wrong") row["connectorid"] = "other";
        if (mode == "inactive") row["statecode"] = 1;
        if (mode == "allowed")
        {
            await Run("apply", s, rebind: true);
            Assert.Equal(Id, row["connectionid"]!.ToString());
            Assert.Equal(2, db.Writes.Count);
        }
        else
        {
            await Assert.ThrowsAsync<Block>(() => Run("apply", s, true, mode != "approval"));
            Assert.Single(db.Writes);
        }
    }

    [Fact]
    public async Task MetadataUpdate()
    {
        var s = Schema.Load("schemas/connections.yaml");
        await Run("apply", s);
        s.ConnectionReferences[0].DisplayName = "Updated";
        cfg.Execution.AllowConnectionReferenceUpdates = s.ConnectionReferences[0].Deployment.AllowUpdate = true;
        await Assert.ThrowsAsync<Block>(() => Run("apply", s));
        await Run("apply", s, true);
        Assert.Equal("Updated", db.Reference!["connectionreferencedisplayname"]!.ToString());
    }

    [Theory]
    [InlineData("version: 2", "version: 1")]
    [InlineData("logicalName: al_caseflowdataverse", "logicalName: bad/key")]
    [InlineData("shared_commondataserviceforapps", "unknown")]
    [InlineData("connection: DataverseMain", "connection: Other")]
    [InlineData("reference: CaseFlowDataverse", "reference: Unknown")]
    [InlineData("authentication: Existing", "authentication: ServicePrincipal")]
    [InlineData("dataverse-main", "bad/profile")]
    [InlineData("reference: CaseFlowDataverse", "logicalName: al_caseflowdataverse")]
    public void RejectSchema(string from, string to)
    {
        var file = Path.Combine(state, "bad.yaml");
        File.WriteAllText(file, File.ReadAllText(SchemaFile).Replace(from, to));
        Assert.Throws<Block>(() => Schema.Load(file));
    }

    [Fact]
    public void FilterSelectsOnlyDependencies()
    {
        var s = Schema.Load(SchemaFile);
        s.Connections.Add(new() { Name = "Other" });
        s.ConnectionReferences.Add(new() { Name = "OtherRef", Connection = "Other" });
        var subset = DependencySet.Select(s, s.Flows.Select(FlowTemplateEngine.Compile), true);
        Assert.Single(subset.Connections);
        Assert.Single(subset.References);
    }
}
