namespace Allsetic.PowerAutomate;

public sealed class CaseFlowAutomatedProfile(bool includeOffice365) : IFlowProfile
{
    static readonly IReadOnlyDictionary<string, string> DataverseOnlyConnections = new Dictionary<string, string>
    {
        ["dataverse"] = FlowTemplateEngine.Connector
    };

    static readonly IReadOnlyDictionary<string, string> NotifyConnections = new Dictionary<string, string>
    {
        ["dataverse"] = FlowTemplateEngine.Connector,
        ["office365"] = FlowTemplateEngine.Office365Connector
    };

    static readonly HashSet<string> AllowedDataverseOperations = new(StringComparer.Ordinal)
    {
        "GetItem",
        "ListRecords",
        "CreateRecord",
        "UpdateOnlyRecord",
        "PerformUnboundAction"
    };

    static readonly HashSet<string> AllowedOffice365Operations = new(StringComparer.Ordinal)
    {
        "SendEmailV2"
    };

    public string ExpectedType => "automated";
    public IReadOnlyDictionary<string, string> RequiredConnections => includeOffice365 ? NotifyConnections : DataverseOnlyConnections;

    public void ValidateSchema(Flow flow)
    {
        var p = flow.Parameters;
        Check(p.EntityName == "" && p.Select == "" && p.Top is null, "ListRows parameters are not supported for automated CaseFlow profiles");
        Check(p.TriggerEntity != "" && p.TriggerFilterAttributes != "" && p.TriggerFilterExpression != "", "Automated CaseFlow flows require triggerEntity, triggerFilterAttributes and triggerFilterExpression");
        if (includeOffice365)
            Check(p.TemplateCode != "" && flow.EnvironmentVariables.Length > 0, "Notification flows require templateCode and non-secret environmentVariables");
    }

    public void Bind(Flow flow, JsonNode data)
    {
        FlowTemplateRegistry.ValidateResilienceScopes(data);
        var props = data["properties"] as JsonObject;
        var def = props?["definition"] as JsonObject;
        var connRefs = props?["connectionReferences"] as JsonObject;
        Check(props != null && def != null && connRefs != null, "Invalid workflow clientdata structure");

        var expectedApis = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [FlowTemplateEngine.Api] = flow.ConnectionLogical("dataverse")
        };
        if (includeOffice365)
            expectedApis[FlowTemplateEngine.Office365Api] = flow.ConnectionLogical("office365");

        Check(connRefs!.Count == expectedApis.Count && expectedApis.Keys.All(connRefs.ContainsKey), "Template connectionReferences must match profile connectors");
        foreach (var pair in expectedApis)
        {
            var entry = connRefs[pair.Key] as JsonObject;
            var conn = entry?["connection"] as JsonObject;
            Check(conn != null, $"Missing connection object for '{pair.Key}'");
            conn!["connectionReferenceLogicalName"] = pair.Value;
        }

        // Validate and bind single Dataverse webhook trigger
        var trigger = def!["triggers"]!.AsObject().Single().Value as JsonObject;
        Check(trigger?["type"]?.ToString() == "OpenApiConnectionWebhook", "Automated CaseFlow flows require an OpenApiConnectionWebhook trigger");
        var triggerInputs = trigger!["inputs"] as JsonObject;
        var triggerHost = triggerInputs?["host"] as JsonObject;
        var triggerParams = triggerInputs?["parameters"] as JsonObject;
        Check(triggerHost != null && triggerParams != null, "Invalid trigger inputs");
        Check(string.Equals(triggerHost!["apiId"]?.ToString(), FlowTemplateEngine.Connector, StringComparison.OrdinalIgnoreCase)
            && triggerHost["connectionName"]?.ToString() == FlowTemplateEngine.Api
            && triggerHost["operationId"]?.ToString() == "SubscribeWebhookTrigger", "Unsupported trigger connector or operation");
        Check(triggerInputs!["authentication"]?.ToString() == "@parameters('$authentication')", "Trigger must use @parameters('$authentication')");
        triggerParams!["subscriptionRequest/entityname"] = flow.Parameters.TriggerEntity;
        triggerParams["subscriptionRequest/filteringattributes"] = flow.Parameters.TriggerFilterAttributes;
        triggerParams["subscriptionRequest/filterexpression"] = flow.Parameters.TriggerFilterExpression;

        // Validate declared environment variable parameters exist in definition.parameters
        var defParams = def["parameters"] as JsonObject;
        Check(defParams != null, "Missing definition.parameters");
        var declaredSchemaNames = defParams!
            .Select(p => (p.Value as JsonObject)?["metadata"]?["schemaName"]?.ToString())
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var envVar in flow.EnvironmentVariables)
            Check(declaredSchemaNames.Contains(envVar), $"Environment variable '{envVar}' must be declared in definition.parameters metadata.schemaName");

        // Recursively validate every action against connector/operation allowlist and bind CustomApiName if present
        var unboundActionCount = 0;
        ValidateAndBindActions(def["actions"]!.AsObject(), flow, ref unboundActionCount);
        if (flow.Parameters.CustomApiName != "")
            Check(unboundActionCount > 0, $"CustomApiName '{flow.Parameters.CustomApiName}' requires a PerformUnboundAction step in template");

        TemplateSanitizer.Validate(data, allowBoundLogicalName: true, forbiddenColumns: flow.ForbiddenColumns);
    }

    void ValidateAndBindActions(JsonObject actions, Flow flow, ref int unboundActionCount)
    {
        foreach (var pair in actions)
        {
            var action = pair.Value!.AsObject();
            var type = action["type"]?.ToString();
            if (type == "OpenApiConnection")
            {
                var inputs = action["inputs"] as JsonObject;
                var host = inputs?["host"] as JsonObject;
                Check(inputs != null && host != null, $"Invalid OpenApiConnection inputs in '{pair.Key}'");
                Check(inputs!["authentication"]?.ToString() == "@parameters('$authentication')", $"Action '{pair.Key}' must use @parameters('$authentication')");
                var apiId = host!["apiId"]?.ToString() ?? "";
                var connName = host["connectionName"]?.ToString() ?? "";
                var opId = host["operationId"]?.ToString() ?? "";

                if (string.Equals(apiId, FlowTemplateEngine.Connector, StringComparison.OrdinalIgnoreCase) && connName == FlowTemplateEngine.Api)
                {
                    Check(AllowedDataverseOperations.Contains(opId), $"Disallowed Dataverse operation '{opId}' in action '{pair.Key}'");
                    if (opId == "PerformUnboundAction")
                    {
                        unboundActionCount++;
                        var parameters = inputs["parameters"] as JsonObject;
                        Check(parameters != null, $"Missing parameters in PerformUnboundAction '{pair.Key}'");
                        if (flow.Parameters.CustomApiName != "")
                            parameters!["actionName"] = flow.Parameters.CustomApiName;
                    }
                }
                else if (includeOffice365 && string.Equals(apiId, FlowTemplateEngine.Office365Connector, StringComparison.OrdinalIgnoreCase) && connName == FlowTemplateEngine.Office365Api)
                {
                    Check(AllowedOffice365Operations.Contains(opId), $"Disallowed Office365 operation '{opId}' in action '{pair.Key}'");
                    if (opId == "SendEmailV2")
                    {
                        Check(action["runtimeConfiguration"]?["retryPolicy"] is null, $"SendEmailV2 action '{pair.Key}' must place retryPolicy inside inputs, not runtimeConfiguration");
                        var retryType = inputs["retryPolicy"]?["type"]?.ToString();
                        Check(string.Equals(retryType, "none", StringComparison.OrdinalIgnoreCase), $"SendEmailV2 action '{pair.Key}' must configure inputs.retryPolicy.type = none");
                    }
                }
                else
                {
                    throw new Block($"Disallowed connector '{apiId}' in action '{pair.Key}'");
                }
            }
            else if (type is "Scope" or "Foreach" or "Until")
            {
                ValidateAndBindActions(action["actions"]!.AsObject(), flow, ref unboundActionCount);
            }
            else if (type == "If")
            {
                ValidateAndBindActions(action["actions"]!.AsObject(), flow, ref unboundActionCount);
                if (action["else"]?["actions"] is JsonObject elseActions)
                    ValidateAndBindActions(elseActions, flow, ref unboundActionCount);
            }
            else if (type == "Switch")
            {
                foreach (var c in action["cases"]!.AsObject())
                    ValidateAndBindActions(c.Value!["actions"]!.AsObject(), flow, ref unboundActionCount);
                if (action["default"]?["actions"] is JsonObject defActions)
                    ValidateAndBindActions(defActions, flow, ref unboundActionCount);
            }
        }
    }

    public async Task Resolve(DataverseApi api, Scope scope, Flow flow)
    {
        var resolver = new ConnectionReferenceResolver(api);
        await resolver.ResolveConnections(scope, flow, RequiredConnections);
        foreach (var entity in flow.Dependencies.Entities)
            await resolver.ResolveEntityColumns(entity.EntitySet, entity.Columns, checkCreate: entity.RequireWrite, checkUpdate: entity.RequireWrite);
        foreach (var key in flow.Dependencies.AlternateKeys)
            await resolver.ResolveAlternateKey(key.Entity, key.Key);
        var apis = new HashSet<string>(flow.Dependencies.CustomApis, StringComparer.OrdinalIgnoreCase);
        if (flow.Parameters.CustomApiName != "")
            apis.Add(flow.Parameters.CustomApiName);
        foreach (var customApi in apis)
            await resolver.ResolveCustomApi(customApi);
        await resolver.ResolveEnvironmentVariables(flow.EnvironmentVariables);
    }

    public IEnumerable<string> PatchInputs(JsonNode deployed, JsonNode desired)
    {
        var curProps = deployed["properties"] as JsonObject;
        var desProps = desired["properties"] as JsonObject;
        if (curProps == null || desProps == null)
            yield break;

        if (!JsonNode.DeepEquals(curProps["connectionReferences"], desProps["connectionReferences"]))
        {
            curProps["connectionReferences"] = desProps["connectionReferences"]!.DeepClone();
            yield return "properties.connectionReferences";
        }

        var curDef = curProps["definition"] as JsonObject;
        var desDef = desProps["definition"] as JsonObject;
        if (curDef == null || desDef == null)
            yield break;

        foreach (var section in new[] { "parameters", "triggers", "actions" })
        {
            if (!JsonNode.DeepEquals(curDef[section], desDef[section]))
            {
                curDef[section] = desDef[section]!.DeepClone();
                yield return "definition." + section;
            }
        }
    }
}
