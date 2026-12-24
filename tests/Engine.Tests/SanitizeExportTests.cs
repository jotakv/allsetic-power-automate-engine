using System.Text.Json;
using System.Text.Json.Nodes;
using Allsetic.PowerAutomate;
using Xunit;

public class SanitizeExportTests
{
    static JsonObject BuildRawSnapshotFromRepoTemplate()
    {
        var baseTemplate = JsonNode.Parse(File.ReadAllText("templates/us-05-2-notify-tech-assignment.json"))!.AsObject();
        // Simulate live DEV Dataverse export: inject bound connection references & volatile runtime metadata
        var props = baseTemplate["properties"]!.AsObject();
        var connRefs = props["connectionReferences"]!.AsObject();
        connRefs["shared_commondataserviceforapps"]!["connection"]!["connectionReferenceLogicalName"] = "al_sharedcommondataserviceforapps";
        connRefs["shared_commondataserviceforapps"]!["id"] = "/providers/Microsoft.PowerApps/apis/shared_commondataserviceforapps";
        connRefs["shared_office365"]!["connection"]!["connectionReferenceLogicalName"] = "al_sharedoffice365_notifications";
        props["environmentName"] = "6c009fef-028f-e06d-a1c2-04c2ff749441";
        props["createdTime"] = "2026-12-15T10:00:00Z";
        props["lastModifiedTime"] = "2026-12-23T12:30:00Z";
        var actions = props["definition"]!["actions"]!.AsObject();
        actions.First().Value!["metadata"] = new JsonObject { ["operationMetadataId"] = Guid.NewGuid().ToString() };

        return new JsonObject
        {
            ["workflowid"] = Guid.NewGuid().ToString(),
            ["name"] = "AL Tech Assignment Notify",
            ["clientdata"] = baseTemplate.ToJsonString()
        };
    }

    [Fact]
    public void SanitizeSnapshotUnwrapsClientDataStripsMetadataAndPassesValidation()
    {
        var raw = BuildRawSnapshotFromRepoTemplate();
        var (sanitized, stripped) = TemplateSanitizer.SanitizeSnapshot(raw);

        Assert.Contains("unwrapped:clientdata", stripped);
        Assert.Contains("removed:operationMetadataId", stripped);
        Assert.Contains("removed:environmentName", stripped);
        Assert.Contains("normalized:connectionReferences.shared_commondataserviceforapps", stripped);

        // Must pass unbound template validation & flow graph validation cleanly
        TemplateSanitizer.Validate(sanitized, allowBoundLogicalName: false);
        FlowTemplateRegistry.ValidateGraph(sanitized);

        var conn = sanitized["properties"]!["connectionReferences"]!["shared_commondataserviceforapps"]!["connection"]!.AsObject();
        Assert.Empty(conn);
    }

    [Fact]
    public void SanitizeSnapshotIsByteForByteDeterministic()
    {
        var raw = BuildRawSnapshotFromRepoTemplate();
        var (first, _) = TemplateSanitizer.SanitizeSnapshot(raw);
        var (second, _) = TemplateSanitizer.SanitizeSnapshot(raw);

        var text1 = TemplateSanitizer.SerializeDeterministic(first);
        var text2 = TemplateSanitizer.SerializeDeterministic(second);
        Assert.Equal(text1, text2);
        Assert.DoesNotContain("\r\n", text1);
    }

    [Fact]
    public void SanitizeSnapshotRefusesLeakedTenantUrlEmailAndMisplacedRetryPolicy()
    {
        // 1. Leaked Dataverse tenant URL
        var withUrl = BuildRawSnapshotFromRepoTemplate();
        withUrl["clientdata"] = withUrl["clientdata"]!.GetValue<string>()
            .Replace("TECH_ASSIGNMENT_EMAIL_V1", "https://org63c8a319.crm4.dynamics.com/test");
        Assert.Throws<Block>(() => TemplateSanitizer.SanitizeSnapshot(withUrl));

        // 2. Leaked literal email address
        var withEmail = BuildRawSnapshotFromRepoTemplate();
        withEmail["clientdata"] = withEmail["clientdata"]!.GetValue<string>()
            .Replace("TECH_ASSIGNMENT_EMAIL_V1", "admin@contoso.onmicrosoft.com");
        Assert.Throws<Block>(() => TemplateSanitizer.SanitizeSnapshot(withEmail));

        // 3. Misplaced runtimeConfiguration.retryPolicy (KB-C10 regression)
        var withBadRetry = BuildRawSnapshotFromRepoTemplate();
        var inner = JsonNode.Parse(withBadRetry["clientdata"]!.GetValue<string>())!.AsObject();
        var firstAction = inner["properties"]!["definition"]!["actions"]!.AsObject().First().Value!.AsObject();
        firstAction["runtimeConfiguration"] = new JsonObject
        {
            ["retryPolicy"] = new JsonObject { ["type"] = "none" }
        };
        withBadRetry["clientdata"] = inner.ToJsonString();
        var ex = Assert.Throws<Block>(() => TemplateSanitizer.SanitizeSnapshot(withBadRetry));
        Assert.Contains("runtimeConfiguration.retryPolicy", ex.Message);
    }
}
