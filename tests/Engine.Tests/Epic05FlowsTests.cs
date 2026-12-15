using Allsetic.PowerAutomate;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

public sealed class Epic05FlowsTests
{
    static Epic05FlowsTests() => Directory.SetCurrentDirectory(Path.GetFullPath("../../../../../", AppContext.BaseDirectory));
    static readonly JsonSerializerOptions PascalJson = new();

    [Fact]
    public void Epic05ManifestCompilesAllFiveFlowsWithResilienceAndPrivacyGuardrails()
    {
        var schema = Schema.Load("schemas/caseflow-epic05.yaml");
        Assert.Equal("CaseFlow", schema.Solution.Name);
        Assert.Equal(5, schema.Flows.Count);

        var compiled = schema.Flows.Select(FlowTemplateEngine.Compile).ToList();
        Assert.Equal(5, compiled.Select(x => x.Flow.WorkflowId).Distinct().Count());
        Assert.Equal(5, compiled.Select(x => FlowTemplateEngine.Hash(x.Data)).Distinct().Count());

        foreach (var item in compiled)
        {
            Assert.Equal("automated", item.Flow.Type);
            Assert.Equal("disabled", item.Flow.Activation.DesiredState);
            FlowTemplateRegistry.ValidateGraph(item.Data);
            FlowTemplateRegistry.ValidateResilienceScopes(item.Data);
            TemplateSanitizer.Validate(item.Data, allowBoundLogicalName: true, forbiddenColumns: item.Flow.ForbiddenColumns);
            Assert.Contains("al_sharedcommondataserviceforapps", item.Data.ToJsonString());
        }

        // Verify US-05.4 explicitly bans internal columns
        var resolution = compiled.Single(x => x.Flow.Name == "ResolutionPublishedNotifyApplicant");
        var rawResolution = resolution.Data.ToJsonString();
        Assert.DoesNotContain("al_internalnotes", rawResolution, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("al_reason", rawResolution, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("al_ispublished eq true and al_iscurrent eq true", rawResolution);
        Assert.Contains("al_PortalBaseUrl", rawResolution);

        // Verify US-05.1 binds al_AssignCaseWork
        var autoAssign = compiled.Single(x => x.Flow.Name == "RequestSubmittedAutoAssign");
        Assert.Contains("al_AssignCaseWork", autoAssign.Data.ToJsonString());
        Assert.Contains("al_requeststatus eq 120910001", autoAssign.Data.ToJsonString());

        // Verify US-05.5 support failure alert has anti-loop guard, non-recursive Scope_Catch and zero citizen PII
        var failureAlert = compiled.Single(x => x.Flow.Name == "AutomationFailureAlertSupport");
        var rawAlert = failureAlert.Data.ToJsonString();
        Assert.Contains("al_deliverystatus eq 120910003", rawAlert);
        Assert.Contains("SUPPORT_FAILURE_ALERT_V1", rawAlert);
        Assert.Contains("al_SupportNotificationEmail", rawAlert);
        Assert.Contains("al_EnvironmentCode", rawAlert);
        Assert.DoesNotContain("al_recipientemail", rawAlert, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("al_applicantcontactid", rawAlert, StringComparison.OrdinalIgnoreCase);
        var catchJson = failureAlert.Data["properties"]!["definition"]!["actions"]!["Scope_Catch"]!.ToJsonString();
        Assert.DoesNotContain("CreateRecord", catchJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("UpdateOnlyRecord", catchJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AutomatedProfileRejectsDisallowedOperationAndMissingEmailRetryNone()
    {
        var schema = Schema.Load("schemas/caseflow-epic05.yaml");
        var notifyFlow = schema.Flows.Single(f => f.Name == "ResolutionPublishedNotifyApplicant");

        // 1. DeleteRecord must be blocked
        var delTemplate = $"templates/tmp_del_{Guid.NewGuid():N}.json";
        // 2. SendEmailV2 without inputs.retryPolicy=none must be blocked
        var retryTemplate = $"templates/tmp_retry_{Guid.NewGuid():N}.json";
        // 3. SendEmailV2 with misplaced runtimeConfiguration.retryPolicy must be blocked
        var misplacedRetryTemplate = $"templates/tmp_misplaced_{Guid.NewGuid():N}.json";
        // 4. Injecting al_internalnotes in US-05.4 must be blocked
        var leakTemplate = $"templates/tmp_leak_{Guid.NewGuid():N}.json";
        try
        {
            var original = File.ReadAllText(notifyFlow.Template);
            File.WriteAllText(delTemplate, original.Replace("\"UpdateOnlyRecord\"", "\"DeleteRecord\""));
            File.WriteAllText(retryTemplate, original.Replace("\"type\": \"none\"", "\"type\": \"default\""));
            File.WriteAllText(misplacedRetryTemplate, original.Replace("\"type\": \"OpenApiConnection\",", "\"type\": \"OpenApiConnection\", \"runtimeConfiguration\": { \"retryPolicy\": { \"type\": \"none\" } },"));
            File.WriteAllText(leakTemplate, original.Replace("al_publicmessage", "al_publicmessage,al_internalnotes"));

            notifyFlow.Template = delTemplate;
            Assert.Throws<Block>(() => FlowTemplateEngine.Compile(notifyFlow));

            notifyFlow.Template = retryTemplate;
            Assert.Throws<Block>(() => FlowTemplateEngine.Compile(notifyFlow));

            notifyFlow.Template = misplacedRetryTemplate;
            Assert.Throws<Block>(() => FlowTemplateEngine.Compile(notifyFlow));

            notifyFlow.Template = leakTemplate;
            Assert.Throws<Block>(() => FlowTemplateEngine.Compile(notifyFlow));
        }
        finally
        {
            if (File.Exists(delTemplate)) File.Delete(delTemplate);
            if (File.Exists(retryTemplate)) File.Delete(retryTemplate);
            if (File.Exists(misplacedRetryTemplate)) File.Delete(misplacedRetryTemplate);
            if (File.Exists(leakTemplate)) File.Delete(leakTemplate);
        }
    }

    [Fact]
    public void DataverseOnlyProfileRejectsOffice365ConnectorInTemplate()
    {
        var schema = Schema.Load("schemas/caseflow-epic05.yaml");
        var autoAssign = schema.Flows.Single(f => f.Name == "RequestSubmittedAutoAssign");
        autoAssign.Template = "templates/us-05-2-notify-tech-assignment.json";
        Assert.Throws<Block>(() => FlowTemplateEngine.Compile(autoAssign));
    }

    [Fact]
    public async Task AutomatedFlowSupportsCreateNoChangeControlledUpdateAndLifecycle()
    {
        var schema = Schema.Load("schemas/caseflow-epic05.yaml");
        var flow = schema.Flows.Single(f => f.Name == "RequestSubmittedAutoAssign");
        var desired = FlowTemplateEngine.Compile(flow);

        var db = new Epic05Server();
        var engine = db.Engine();
        var scope = await engine.Inspect();

        // 1. Plan -> CREATE
        var plan = await engine.Read(desired, scope);
        Assert.Equal("CREATE", plan.Status);
        Assert.Empty(db.Writes);

        // 2. Apply -> POST draft into CaseFlow
        await engine.Apply([plan], scope, approved: false);
        Assert.Single(db.Writes);
        Assert.Equal("CaseFlow", db.SolutionHeader);

        // 3. Re-read -> NO CHANGE
        scope = await engine.Inspect();
        plan = await engine.Read(desired, scope);
        Assert.Equal("NO CHANGE", plan.Status);
        Assert.Equal(0, plan.State);

        // 4. Modify trigger filter in code -> requires allowUpdate + --approve-updates
        flow.Parameters.TriggerFilterExpression = "al_requeststatus eq 120910001 and statecode eq 0";
        var updatedDesired = FlowTemplateEngine.Compile(flow);
        Assert.Equal("BLOCKED", (await engine.Read(updatedDesired, scope)).Status);

        flow.Deployment.AllowUpdate = true;
        var updatePlan = await engine.Read(updatedDesired, scope);
        Assert.Equal("UPDATE", updatePlan.Status);
        Assert.Contains("definition.triggers", updatePlan.Detail);

        await Assert.ThrowsAsync<Block>(() => engine.Apply([updatePlan], scope, approved: false));
        await engine.Apply([updatePlan], scope, approved: true);
        Assert.Equal(2, db.Writes.Count);

        // 5. Re-read -> NO CHANGE, then enable & disable
        scope = await engine.Inspect();
        var afterUpdate = await engine.Read(updatedDesired, scope);
        Assert.Equal("NO CHANGE", afterUpdate.Status);

        await engine.SetState(afterUpdate, scope, enable: true, allowActivation: true);
        Assert.Equal(1, (await engine.Read(updatedDesired, scope)).State);
        await engine.SetState(await engine.Read(updatedDesired, scope), scope, enable: false, allowActivation: false);
        Assert.Equal(0, (await engine.Read(updatedDesired, scope)).State);
    }

    sealed class Epic05Server : HttpMessageHandler
    {
        readonly Guid user = Guid.NewGuid(), solution = Guid.NewGuid(), dvRef = Guid.NewGuid();
        public JsonNode? Row;
        public string? SolutionHeader;
        public List<string> Writes = [];

        public FlowEngine Engine() => new(new DataverseApi(new HttpClient(this) { BaseAddress = new Uri("https://example.invalid/") }, delay: (_, _) => Task.CompletedTask), "CaseFlow", user);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken cancel)
        {
            var url = Uri.UnescapeDataString(req.RequestUri!.PathAndQuery);
            HttpResponseMessage Ok(object data) => new(HttpStatusCode.OK) { Content = JsonContent.Create(data, options: PascalJson) };
            HttpResponseMessage Rows(params object[] data) => Ok(new { value = data });

            if (req.Method != HttpMethod.Get)
            {
                var body = await req.Content!.ReadAsStringAsync(cancel);
                Writes.Add(body);
                var node = JsonNode.Parse(body)!;
                if (req.Method == HttpMethod.Post)
                {
                    SolutionHeader = req.Headers.GetValues("MSCRM.SolutionUniqueName").Single();
                    Row = node;
                    Row["statecode"] = 0;
                    Row["_ownerid_value"] = user.ToString();
                    Row["ismanaged"] = false;
                    Row["@odata.etag"] = "W/\"100\"";
                }
                else
                {
                    foreach (var field in node.AsObject())
                        Row![field.Key] = field.Value?.DeepClone();
                }

                return new(HttpStatusCode.NoContent);
            }

            if (url.StartsWith("/solutions?")) return Rows(new { solutionid = solution, ismanaged = false, _publisherid_value = user });
            if (url.StartsWith("/solutioncomponents?"))
            {
                if (url.Contains(dvRef.ToString())) return Rows(new { objectid = dvRef });
                return Row == null ? Rows() : Rows(new { objectid = Row["workflowid"], _solutionid_value = solution });
            }
            if (url.StartsWith("/workflows?")) return Row == null ? Rows() : Rows(Row);
            if (url.StartsWith("/connectionreferences?")) return Rows(new { connectionreferenceid = dvRef, connectionid = "bound-dv", connectorid = FlowTemplateEngine.Connector, statecode = 0 });
            if (url.Contains("IsOptimisticConcurrencyEnabled")) return Ok(new { IsOptimisticConcurrencyEnabled = true });
            if (url.Contains("RetrievePrincipalAccess")) return Ok(new { AccessRights = "ReadAccess, WriteAccess" });
            if (url.StartsWith("/EntityDefinitions(") && url.Contains("/Attributes?"))
                return Rows(new { LogicalName = "col", IsValidForRead = true, IsValidForCreate = true, IsValidForUpdate = true });
            if (url.StartsWith("/EntityDefinitions(") && url.Contains("/Keys?"))
                return Rows(new { LogicalName = "key", EntityKeyIndexStatus = "Active" });
            if (url.StartsWith("/EntityDefinitions?"))
                return Rows(new { LogicalName = "al_entity" });
            if (url.StartsWith("/customapis?"))
                return Rows(new { customapiid = Guid.NewGuid(), uniquename = "al_AssignCaseWork", statecode = 0, isprivate = false });
            throw new Exception("Unhandled URL: " + url);
        }
    }
}
