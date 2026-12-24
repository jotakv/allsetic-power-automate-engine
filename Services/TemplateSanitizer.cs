using System.Text.RegularExpressions;

namespace Allsetic.PowerAutomate;
public static class TemplateSanitizer
{
    static readonly Regex DataverseUrl = new(@"https?://[^""'\s]*\.crm[0-9]*\.dynamics\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex PortalUrl = new(@"https?://[^""'\s]*\.powerappsportals\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex LiteralEmail = new(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SecretMarker = new(@"(\bBearer\s+\S|SharedAccessSignature|client_secret|-----BEGIN\s|[?&]sig=)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static readonly HashSet<string> VolatileMetadataKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "workflowid",
        "workflowEntityId",
        "operationMetadataId",
        "environmentName",
        "createdTime",
        "lastModifiedTime",
        "connectionId",
        "sharedConnectionId"
    };

    static readonly JsonSerializerOptions DeterministicJsonOptions = new()
    {
        WriteIndented = true
    };

    public static void Validate(JsonNode data, bool allowBoundLogicalName = false, IEnumerable<string>? forbiddenColumns = null)
    {
        if (data["properties"]?["connectionReferences"] is JsonObject refs)
        {
            foreach (var pair in refs)
            {
                Check(pair.Value is JsonObject entry && entry["connection"] is JsonObject, "Invalid connectionReference entry");
                var conn = pair.Value!["connection"]!.AsObject();
                if (!allowBoundLogicalName)
                {
                    Check(conn.Count == 0, "Template connectionReferences must not embed connection details");
                }
                else
                {
                    Check(conn.Count == 0 || (conn.Count == 1 && conn.TryGetPropertyValue("connectionReferenceLogicalName", out var val) && val is JsonValue jv && jv.TryGetValue<string>(out var logical) && Key(logical) != ""), "Bound connectionReferences may only contain connectionReferenceLogicalName");
                }
            }
        }

        var blocked = forbiddenColumns?.Where(c => !string.IsNullOrWhiteSpace(c)).ToArray() ?? [];
        Walk(data, blocked);
    }

    public static (JsonNode Sanitized, List<string> Stripped) SanitizeSnapshot(JsonNode raw, IEnumerable<string>? forbiddenColumns = null)
    {
        var stripped = new List<string>();
        JsonNode root = raw;

        if (root is JsonObject wrapper && wrapper.TryGetPropertyValue("clientdata", out var clientDataNode) && clientDataNode != null)
        {
            stripped.Add("unwrapped:clientdata");
            if (clientDataNode is JsonValue cv && cv.TryGetValue<string>(out var clientDataJson))
            {
                root = JsonNode.Parse(clientDataJson, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })
                    ?? throw new Block("Empty clientdata JSON in snapshot");
            }
            else
            {
                root = clientDataNode.DeepClone();
            }
        }
        else
        {
            root = root.DeepClone();
        }

        Check(root is JsonObject obj && obj["properties"] is JsonObject props && props["definition"] is JsonObject,
            "Snapshot must contain properties.definition (or a Dataverse workflow wrapper with clientdata)");

        var rootObj = root.AsObject();
        var properties = rootObj["properties"]!.AsObject();

        // Strip volatile top-level / nested runtime metadata keys.
        StripVolatile(rootObj, stripped);

        // Normalize connectionReferences to unbound template placeholders.
        if (properties["connectionReferences"] is JsonObject connRefs)
        {
            foreach (var pair in connRefs.ToList())
            {
                if (pair.Value is not JsonObject entry)
                    throw new Block($"Invalid connectionReference '{pair.Key}' in snapshot");
                var apiName = entry["api"]?["name"]?.GetValue<string>() ?? pair.Key;
                var runtimeSource = entry["runtimeSource"]?.GetValue<string>() ?? "embedded";
                connRefs[pair.Key] = new JsonObject
                {
                    ["runtimeSource"] = runtimeSource,
                    ["connection"] = new JsonObject(),
                    ["api"] = new JsonObject { ["name"] = apiName }
                };
                stripped.Add($"normalized:connectionReferences.{pair.Key}");
            }
        }

        // Enforce KB-C10 retryPolicy placement rule across all actions.
        if (properties["definition"]?["actions"] is JsonObject actions)
            ValidateRetryPolicyPlacement(actions);

        // Fail-closed validation on sanitized output.
        Validate(rootObj, allowBoundLogicalName: false, forbiddenColumns: forbiddenColumns);

        var sorted = SortDeterministically(rootObj);
        return (sorted, stripped);
    }

    public static string SerializeDeterministic(JsonNode node)
    {
        var sorted = SortDeterministically(node);
        return sorted.ToJsonString(DeterministicJsonOptions).Replace("\r\n", "\n") + "\n";
    }

    static void StripVolatile(JsonNode? node, List<string> stripped)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    if (VolatileMetadataKeys.Contains(key))
                    {
                        obj.Remove(key);
                        stripped.Add($"removed:{key}");
                    }
                    else
                    {
                        StripVolatile(obj[key], stripped);
                    }
                }
                break;
            case JsonArray arr:
                foreach (var item in arr)
                    StripVolatile(item, stripped);
                break;
        }
    }

    static void ValidateRetryPolicyPlacement(JsonObject actions)
    {
        foreach (var pair in actions)
        {
            if (pair.Value is not JsonObject action)
                continue;
            if (action["runtimeConfiguration"] is JsonObject rc && rc.ContainsKey("retryPolicy"))
                throw new Block($"Misplaced runtimeConfiguration.retryPolicy in action '{pair.Key}'; use inputs.retryPolicy instead");
            if (action["actions"] is JsonObject nested)
                ValidateRetryPolicyPlacement(nested);
            if (action["else"] is JsonObject elseBlock && elseBlock["actions"] is JsonObject elseActions)
                ValidateRetryPolicyPlacement(elseActions);
            if (action["cases"] is JsonObject cases)
            {
                foreach (var c in cases)
                {
                    if (c.Value is JsonObject caseObj && caseObj["actions"] is JsonObject caseActions)
                        ValidateRetryPolicyPlacement(caseActions);
                }
            }
        }
    }

    static JsonNode SortDeterministically(JsonNode node) => node switch
    {
        JsonObject obj => new JsonObject(obj.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => KeyValuePair.Create(p.Key, p.Value is null ? null : SortDeterministically(p.Value)))),
        JsonArray arr => new JsonArray(arr.Select(item => item is null ? null : SortDeterministically(item)).ToArray()),
        _ => node.DeepClone()
    };

    static void Walk(JsonNode? node, string[] forbiddenColumns)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var pair in obj)
                {
                    InspectText(pair.Key, forbiddenColumns, isPropertyKey: true);
                    Walk(pair.Value, forbiddenColumns);
                }

                break;
            case JsonArray arr:
                foreach (var item in arr)
                    Walk(item, forbiddenColumns);
                break;
            case JsonValue val when val.TryGetValue<string>(out var text):
                InspectText(text, forbiddenColumns, isPropertyKey: false);
                break;
        }
    }

    static void InspectText(string text, string[] forbiddenColumns, bool isPropertyKey)
    {
        Check(!DataverseUrl.IsMatch(text), "Forbidden hardcoded Dataverse URL in template/contract");
        Check(!PortalUrl.IsMatch(text), "Forbidden hardcoded Power Pages URL in template/contract");
        if (!isPropertyKey || !text.Contains("@odata.", StringComparison.OrdinalIgnoreCase))
            Check(!LiteralEmail.IsMatch(text), "Forbidden literal email address in template/contract");
        Check(!SecretMarker.IsMatch(text), "Forbidden secret or token marker in template/contract");
        foreach (var col in forbiddenColumns)
            Check(!text.Contains(col, StringComparison.OrdinalIgnoreCase), $"Forbidden sensitive column reference '{col}' in template/contract");
    }
}
