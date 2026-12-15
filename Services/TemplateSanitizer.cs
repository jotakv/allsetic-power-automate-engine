using System.Text.RegularExpressions;

namespace Allsetic.PowerAutomate;
public static class TemplateSanitizer
{
    static readonly Regex DataverseUrl = new(@"https?://[^""'\s]*\.crm[0-9]*\.dynamics\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex PortalUrl = new(@"https?://[^""'\s]*\.powerappsportals\.com", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex LiteralEmail = new(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex SecretMarker = new(@"(\bBearer\s+\S|SharedAccessSignature|client_secret|-----BEGIN\s|[?&]sig=)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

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
