using Allsetic.PowerAutomate;
using static Allsetic.PowerAutomate.Guard;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

public sealed class FoundationTests
{
    static FoundationTests() => Directory.SetCurrentDirectory(Path.GetFullPath("../../../../../", AppContext.BaseDirectory));

    sealed class DummyAutomatedProfile : IFlowProfile
    {
        static readonly IReadOnlyDictionary<string, string> Connections = new Dictionary<string, string>
        {
            ["dataverse"] = FlowTemplateEngine.Connector,
            ["office365"] = FlowTemplateEngine.Office365Connector
        };

        public string ExpectedType => "automated";
        public IReadOnlyDictionary<string, string> RequiredConnections => Connections;
        public void ValidateSchema(Flow flow) => Check(flow.Parameters.TriggerEntity != "", "TriggerEntity required");
        public void Bind(Flow flow, JsonNode template) { }
        public Task Resolve(DataverseApi api, Scope scope, Flow flow) => new ConnectionReferenceResolver(api).ResolveConnections(scope, flow, Connections);
        public IEnumerable<string> PatchInputs(JsonNode deployed, JsonNode desired) => [];
    }

    static string WriteTempYaml(string content)
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, content);
        return path;
    }

    static string AutomatedYaml(string profile, string type = "automated", string desiredState = "disabled", string connections = """
      dataverse:
        logicalName: al_sharedcommondataserviceforapps
      office365:
        logicalName: al_sharedoffice365_notifications
""", string filterExpr = "al_ispublished eq true and al_iscurrent eq true") => $$"""
version: 1
solution:
  name: CaseFlow
flows:
  - name: TestAutomatedFlow
    id: {{Guid.NewGuid():D}}
    displayName: ALLSETIC Test Automated Flow
    description: Synthetic automated test flow
    type: {{type}}
    profile: {{profile}}
    template: templates/list-rows.json
    parameters:
      triggerEntity: al_resolution
      triggerFilterAttributes: al_ispublished,al_iscurrent
      triggerFilterExpression: "{{filterExpr}}"
      customApiName: al_AssignCaseWork
      templateCode: RESOLUTION_PUBLIC_EMAIL_V1
    connectionReferences:
{{connections}}
    environmentVariables:
      - al_PortalBaseUrl
    activation:
      desiredState: {{desiredState}}
    deployment:
      allowCreate: true
      allowUpdate: false
""";

    [Fact]
    public void T_FND_01_AutomatedDisabledAllowedAndEnabledRejected()
    {
        var profile = $"test-auto-{Guid.NewGuid():N}";
        using var _ = FlowTemplateRegistry.RegisterForTest(profile, new DummyAutomatedProfile());
        var okPath = WriteTempYaml(AutomatedYaml(profile));
        var badPath = WriteTempYaml(AutomatedYaml(profile, desiredState: "enabled"));
        try
        {
            var schema = Schema.Load(okPath);
            var flow = schema.Flows.Single();
            Assert.Equal("automated", flow.Type);
            Assert.Equal("disabled", flow.Activation.DesiredState);
            Assert.Equal("al_sharedcommondataserviceforapps", flow.ConnectionLogical("dataverse"));
            Assert.Equal("al_sharedoffice365_notifications", flow.ConnectionLogical("office365"));
            Assert.Throws<Block>(() => Schema.Load(badPath));
        }
        finally
        {
            File.Delete(okPath);
            File.Delete(badPath);
        }
    }

    [Fact]
    public void T_FND_02_TypeMustMatchProfileExpectedType()
    {
        var profile = $"test-auto-{Guid.NewGuid():N}";
        using var _ = FlowTemplateRegistry.RegisterForTest(profile, new DummyAutomatedProfile());
        var mismatchAutomated = WriteTempYaml(File.ReadAllText("schemas/flows.yaml").Replace("type: instant", "type: automated"));
        var mismatchInstant = WriteTempYaml(AutomatedYaml(profile, type: "instant"));
        try
        {
            Assert.Throws<Block>(() => Schema.Load(mismatchAutomated));
            Assert.Throws<Block>(() => Schema.Load(mismatchInstant));
        }
        finally
        {
            File.Delete(mismatchAutomated);
            File.Delete(mismatchInstant);
        }
    }

    [Fact]
    public void T_FND_03_ConnectionReferencesMustMatchProfileExactly()
    {
        var profile = $"test-auto-{Guid.NewGuid():N}";
        using var _ = FlowTemplateRegistry.RegisterForTest(profile, new DummyAutomatedProfile());
        var missingOne = WriteTempYaml(AutomatedYaml(profile, connections: """
      dataverse:
        logicalName: al_sharedcommondataserviceforapps
"""));
        var extraOne = WriteTempYaml(AutomatedYaml(profile, connections: """
      dataverse:
        logicalName: al_sharedcommondataserviceforapps
      office365:
        logicalName: al_sharedoffice365_notifications
      extra:
        logicalName: al_extra
"""));
        try
        {
            Assert.Throws<Block>(() => Schema.Load(missingOne));
            Assert.Throws<Block>(() => Schema.Load(extraOne));
        }
        finally
        {
            File.Delete(missingOne);
            File.Delete(extraOne);
        }
    }

    [Theory]
    [InlineData("al_requeststatus eq 120910001; drop table")]
    [InlineData("@parameters('x')")]
    [InlineData("al_requeststatus eq 120910001 -- comment")]
    [InlineData("al_requeststatus eq 120910001 /* comment */")]
    [InlineData("(al_requeststatus eq 120910001")]
    [InlineData("al_requeststatus eq 120910001)")]
    [InlineData("al_code eq 'unterminated")]
    public void T_FND_04_RejectsUnsafeFilterExpressionAndAutomatedParamsOnInstantProfile(string badExpr)
    {
        var profile = $"test-auto-{Guid.NewGuid():N}";
        using var _ = FlowTemplateRegistry.RegisterForTest(profile, new DummyAutomatedProfile());
        var badFilterPath = WriteTempYaml(AutomatedYaml(profile, filterExpr: badExpr));
        var badInstantParam = WriteTempYaml(File.ReadAllText("schemas/flows.yaml").Replace("top: 1", "top: 1\n      customApiName: al_AssignCaseWork"));
        try
        {
            Assert.Throws<Block>(() => Schema.Load(badFilterPath));
            Assert.Throws<Block>(() => Schema.Load(badInstantParam));
        }
        finally
        {
            File.Delete(badFilterPath);
            File.Delete(badInstantParam);
        }
    }

    static JsonNode ResilientFlowJson() => JsonNode.Parse("""
{
  "schemaVersion": "1.0.0.0",
  "properties": {
    "connectionReferences": {
      "shared_commondataserviceforapps": { "runtimeSource": "embedded", "connection": {}, "api": { "name": "shared_commondataserviceforapps" } }
    },
    "definition": {
      "triggers": { "When_row_modified": { "type": "OpenApiConnectionWebhook" } },
      "actions": {
        "Scope_Try": {
          "type": "Scope",
          "runAfter": {},
          "actions": {
            "Check_Condition": {
              "type": "If",
              "runAfter": {},
              "actions": {
                "Loop_Items": {
                  "type": "Foreach",
                  "runAfter": {},
                  "actions": {
                    "Switch_Role": {
                      "type": "Switch",
                      "runAfter": {},
                      "cases": {
                        "Officer": {
                          "actions": { "Compose_Officer": { "type": "Compose", "runAfter": {} } }
                        }
                      },
                      "default": {
                        "actions": { "Compose_Default": { "type": "Compose", "runAfter": {} } }
                      }
                    }
                  }
                }
              },
              "else": {
                "actions": { "Compose_Skip": { "type": "Compose", "runAfter": {} } }
              }
            }
          }
        },
        "Scope_Catch": {
          "type": "Scope",
          "runAfter": { "Scope_Try": ["Failed", "TimedOut"] },
          "actions": { "Log_Failure": { "type": "Compose", "runAfter": {} } }
        },
        "Scope_Finally": {
          "type": "Scope",
          "runAfter": { "Scope_Catch": ["Succeeded", "Failed", "Skipped", "TimedOut"] },
          "actions": { "Emit_Correlation": { "type": "Compose", "runAfter": {} } }
        }
      }
    }
  }
}
""")!;

    [Fact]
    public void T_FND_05_ValidateGraphSupportsNestedCompoundBlocks()
    {
        var flow = ResilientFlowJson();
        FlowTemplateRegistry.ValidateGraph(flow);
        FlowTemplateRegistry.ValidateResilienceScopes(flow);
    }

    [Fact]
    public void T_FND_06_ValidateGraphRejectsInvalidNestedGraphs()
    {
        // Cycle inside Scope_Try
        var cyclic = ResilientFlowJson();
        cyclic["properties"]!["definition"]!["actions"]!["Scope_Try"]!["actions"]!["Check_Condition"]!["runAfter"]!["Check_Condition"] = new JsonArray("Succeeded");
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateGraph(cyclic));

        // Unknown action inside If.else
        var unknownElse = ResilientFlowJson();
        unknownElse["properties"]!["definition"]!["actions"]!["Scope_Try"]!["actions"]!["Check_Condition"]!["else"]!["actions"]!["Compose_Skip"]!["runAfter"]!["Ghost"] = new JsonArray("Succeeded");
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateGraph(unknownElse));

        // Invalid runAfter state inside Foreach
        var badStatus = ResilientFlowJson();
        badStatus["properties"]!["definition"]!["actions"]!["Scope_Try"]!["actions"]!["Check_Condition"]!["actions"]!["Loop_Items"]!["actions"]!["Switch_Role"]!["runAfter"]!["Switch_Role"] = new JsonArray("Bogus");
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateGraph(badStatus));

        // Empty Scope
        var emptyScope = ResilientFlowJson();
        emptyScope["properties"]!["definition"]!["actions"]!["Scope_Catch"]!["actions"] = new JsonObject();
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateGraph(emptyScope));
    }

    [Fact]
    public void T_FND_07_ValidateGraphRejectsExcessDepthAndTotalActions()
    {
        // Nest 10 Scopes (> MaxDepth 8)
        JsonObject inner = new() { ["Leaf"] = new JsonObject { ["type"] = "Compose", ["runAfter"] = new JsonObject() } };
        for (var i = 0; i < 10; i++)
            inner = new JsonObject { [$"Scope_{i}"] = new JsonObject { ["type"] = "Scope", ["runAfter"] = new JsonObject(), ["actions"] = inner } };
        var deep = new JsonObject
        {
            ["properties"] = new JsonObject
            {
                ["definition"] = new JsonObject
                {
                    ["triggers"] = new JsonObject { ["manual"] = new JsonObject { ["type"] = "Request" } },
                    ["actions"] = inner
                }
            }
        };
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateGraph(deep));

        // 130 nested actions inside one Scope (> 128)
        var many = new JsonObject();
        for (var i = 0; i < 130; i++)
            many[$"A_{i}"] = new JsonObject { ["type"] = "Compose", ["runAfter"] = new JsonObject() };
        var wide = new JsonObject
        {
            ["properties"] = new JsonObject
            {
                ["definition"] = new JsonObject
                {
                    ["triggers"] = new JsonObject { ["manual"] = new JsonObject { ["type"] = "Request" } },
                    ["actions"] = new JsonObject { ["Scope_Big"] = new JsonObject { ["type"] = "Scope", ["runAfter"] = new JsonObject(), ["actions"] = many } }
                }
            }
        };
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateGraph(wide));
    }

    [Fact]
    public void T_FND_08_ValidateResilienceScopesEnforcesTryCatchFinallyContract()
    {
        var missingTimedOut = ResilientFlowJson();
        missingTimedOut["properties"]!["definition"]!["actions"]!["Scope_Catch"]!["runAfter"]!["Scope_Try"] = new JsonArray("Failed");
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateResilienceScopes(missingTimedOut));

        var catchOnSucceeded = ResilientFlowJson();
        catchOnSucceeded["properties"]!["definition"]!["actions"]!["Scope_Catch"]!["runAfter"]!["Scope_Try"] = new JsonArray("Succeeded", "Failed", "TimedOut");
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateResilienceScopes(catchOnSucceeded));

        var incompleteFinally = ResilientFlowJson();
        incompleteFinally["properties"]!["definition"]!["actions"]!["Scope_Finally"]!["runAfter"]!["Scope_Catch"] = new JsonArray("Succeeded", "Failed");
        Assert.Throws<Block>(() => FlowTemplateRegistry.ValidateResilienceScopes(incompleteFinally));
    }

    sealed class ResolverStub(Func<string, HttpResponseMessage> handler) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = Uri.UnescapeDataString(request.RequestUri!.PathAndQuery);
            Urls.Add(url);
            return Task.FromResult(handler(url));
        }

        public DataverseApi Api() => new(new HttpClient(this) { BaseAddress = new Uri("https://example.invalid/api/data/v9.2/") }, delay: (_, _) => Task.CompletedTask);
    }

    static readonly JsonSerializerOptions PascalJson = new();
    static HttpResponseMessage OkRows(params object[] rows) => new(HttpStatusCode.OK) { Content = JsonContent.Create(new { value = rows }, options: PascalJson) };
    static HttpResponseMessage OkObj(object data) => new(HttpStatusCode.OK) { Content = JsonContent.Create(data, options: PascalJson) };

    [Fact]
    public async Task T_FND_09_ResolverValidatesMultiConnectionsKeysCustomApiAndEnvVars()
    {
        var solId = Guid.NewGuid();
        var dvRefId = Guid.NewGuid();
        var o365RefId = Guid.NewGuid();
        var scope = new Scope(solId, Guid.NewGuid(), Guid.NewGuid(), false, []);
        var stub = new ResolverStub(url =>
        {
            if (url.Contains("al_sharedcommondataserviceforapps"))
                return OkRows(new { connectionreferenceid = dvRefId, connectionid = "conn-dv", connectorid = FlowTemplateEngine.Connector, statecode = 0 });
            if (url.Contains("al_sharedoffice365_notifications"))
                return OkRows(new { connectionreferenceid = o365RefId, connectionid = "conn-mail", connectorid = FlowTemplateEngine.Office365Connector, statecode = 0 });
            if (url.StartsWith("/api/data/v9.2/solutioncomponents?"))
                return OkRows(new { objectid = url.Contains(dvRefId.ToString()) ? dvRefId : o365RefId });
            if (url.Contains("EntityDefinitions?") && url.Contains("al_communicationlogs"))
                return OkRows(new { LogicalName = "al_communicationlog" });
            if (url.Contains("/Attributes?") && url.Contains("al_idempotencykey"))
                return OkRows(new { LogicalName = "al_idempotencykey", IsValidForRead = true, IsValidForCreate = true, IsValidForUpdate = true });
            if (url.Contains("/Keys?") && url.Contains("al_comm_idempotency_key"))
                return OkRows(new { LogicalName = "al_comm_idempotency_key", EntityKeyIndexStatus = "Active" });
            if (url.Contains("/Keys?") && url.Contains("al_inactive_key"))
                return OkRows(new { LogicalName = "al_inactive_key", EntityKeyIndexStatus = "Pending" });
            if (url.Contains("/customapis?") && url.Contains("al_AssignCaseWork") && url.Contains("isprivate eq false"))
                return OkRows(new { customapiid = Guid.NewGuid(), uniquename = "al_AssignCaseWork", statecode = 0, isprivate = false });
            if (url.Contains("/customapis?"))
                return OkRows();
            if (url.Contains("RetrieveEnvironmentVariableValue") && url.Contains("al_PortalBaseUrl"))
                return OkObj(new { Value = "https://portal.example.invalid" });
            if (url.Contains("RetrieveEnvironmentVariableValue"))
                return OkObj(new { Value = "" });
            throw new Exception("Unexpected URL: " + url);
        });

        var resolver = new ConnectionReferenceResolver(stub.Api());
        var flow = new Flow
        {
            ConnectionReferences = new()
            {
                ["dataverse"] = new() { LogicalName = "al_sharedcommondataserviceforapps" },
                ["office365"] = new() { LogicalName = "al_sharedoffice365_notifications" }
            }
        };

        await resolver.ResolveConnections(scope, flow, new Dictionary<string, string>
        {
            ["dataverse"] = FlowTemplateEngine.Connector,
            ["office365"] = FlowTemplateEngine.Office365Connector
        });
        var table = await resolver.ResolveEntityColumns("al_communicationlogs", ["al_idempotencykey"], checkCreate: true, checkUpdate: true);
        Assert.Equal("al_communicationlog", table);
        await resolver.ResolveAlternateKey("al_communicationlog", "al_comm_idempotency_key");
        await Assert.ThrowsAsync<Block>(() => resolver.ResolveAlternateKey("al_communicationlog", "al_inactive_key"));
        await resolver.ResolveCustomApi("al_AssignCaseWork");
        await Assert.ThrowsAsync<Block>(() => resolver.ResolveCustomApi("al_PrivateOrMissingApi"));
        await resolver.ResolveEnvironmentVariables(["al_PortalBaseUrl"]);
        await Assert.ThrowsAsync<Block>(() => resolver.ResolveEnvironmentVariables(["al_MissingVar"]));
    }

    [Fact]
    public async Task T_FND_10_DiagnosticsConnectionsAcceptsDataverseAndOffice365()
    {
        var solId = Guid.NewGuid();
        var dvId = Guid.NewGuid();
        var o365Id = Guid.NewGuid();
        var otherId = Guid.NewGuid();
        var scope = new Scope(solId, Guid.NewGuid(), Guid.NewGuid(), false, []);
        var stub = new ResolverStub(url =>
        {
            if (url.StartsWith("/api/data/v9.2/connectionreferences?"))
                return OkRows(
                    new { connectionreferenceid = dvId, connectionreferencelogicalname = "al_dv", connectorid = FlowTemplateEngine.Connector, statecode = 0, connectionid = "c1" },
                    new { connectionreferenceid = o365Id, connectionreferencelogicalname = "al_mail", connectorid = FlowTemplateEngine.Office365Connector, statecode = 0, connectionid = "c2" },
                    new { connectionreferenceid = otherId, connectionreferencelogicalname = "al_bad", connectorid = "/providers/Microsoft.PowerApps/apis/shared_unknown", statecode = 0, connectionid = "c3" });
            if (url.StartsWith("/api/data/v9.2/solutioncomponents?"))
                return OkRows(new { objectid = solId });
            throw new Exception("Unexpected URL: " + url);
        });

        var writer = new StringWriter();
        var original = Console.Out;
        try
        {
            Console.SetOut(writer);
            await Diagnostics.Connections(stub.Api(), scope);
        }
        finally
        {
            Console.SetOut(original);
        }

        var output = writer.ToString();
        Assert.Contains("al_dv RESOLVED RUNTIME_UNVERIFIED", output);
        Assert.Contains("al_mail RESOLVED RUNTIME_UNVERIFIED", output);
        Assert.Contains("al_bad WRONG_CONNECTOR", output);
    }

    [Theory]
    [InlineData("https://org12345.crm4.dynamics.com/api/data/v9.2/")]
    [InlineData("https://caseflow-dev.powerappsportals.com/requests")]
    [InlineData("citizen.real@example.com")]
    [InlineData("Bearer eyJhbGciOiJIUzI1NiJ9.token")]
    [InlineData("https://storage.blob.core.windows.net/c?sig=abc123")]
    public void T_FND_11_TemplateSanitizerRejectsLeaksAndForbiddenColumns(string leakedLiteral)
    {
        var bad = JsonNode.Parse(File.ReadAllText("templates/list-rows.json"))!;
        bad["properties"]!["definition"]!["actions"]!["List_rows"]!["metadata"]!["note"] = leakedLiteral;
        Assert.Throws<Block>(() => TemplateSanitizer.Validate(bad));

        var embeddedConn = JsonNode.Parse(File.ReadAllText("templates/list-rows.json"))!;
        embeddedConn["properties"]!["connectionReferences"]!["shared_commondataserviceforapps"]!["connection"]!["connectionId"] = "raw-conn-id";
        Assert.Throws<Block>(() => TemplateSanitizer.Validate(embeddedConn, allowBoundLogicalName: false));
        Assert.Throws<Block>(() => TemplateSanitizer.Validate(embeddedConn, allowBoundLogicalName: true));

        var internalLeak = JsonNode.Parse(File.ReadAllText("templates/list-rows.json"))!;
        internalLeak["properties"]!["definition"]!["actions"]!["List_rows"]!["inputs"]!["parameters"]!["$select"] = "al_publicmessage,al_internalnotes";
        Assert.Throws<Block>(() => TemplateSanitizer.Validate(internalLeak, forbiddenColumns: ["al_internalnotes"]));
    }

    [Fact]
    public void T_FND_12_AllRepositoryTemplatesAndContractsPassSanitizer()
    {
        var files = Directory.GetFiles("templates", "*.json")
            .Where(f => !Path.GetFileName(f).StartsWith("tmp_", StringComparison.OrdinalIgnoreCase))
            .Concat(Directory.GetFiles("Services", "*.contract.json"))
            .ToArray();
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var node = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })!;
            TemplateSanitizer.Validate(node, allowBoundLogicalName: false);
        }
    }
}
