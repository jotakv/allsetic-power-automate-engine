using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace Allsetic.PowerAutomate;
public sealed class DataverseApi(HttpClient http, CancellationToken cancellation = default, Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    public Task Pause(int attempt) => (delay ?? Task.Delay)(TimeSpan.FromMilliseconds(250 * (1 << attempt) + Random.Shared.Next(100)), cancellation);
    Uri Trusted(string path)
    {
        var root = http.BaseAddress!;
        var url = new Uri(root, path);
        Check(url.Scheme == Uri.UriSchemeHttps && url.Authority == root.Authority && url.UserInfo == "" && url.Fragment == "" && root.IsBaseOf(url), "BLOCKED invalid Dataverse continuation origin");
        return url;
    }

    public async Task<JsonNode> Get(string path)
    {
        var url = Trusted(path);
        for (int i = 0;; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.TryAddWithoutValidation("If-None-Match", "null");
            try
            {
                using var response = await http.SendAsync(request, cancellation);
                if (i < 3 && (int)response.StatusCode is 408 or 429 or 500 or 502 or 503 or 504)
                {
                    var retry = response.Headers.RetryAfter;
                    var wait = retry?.Delta ?? (retry?.Date - DateTimeOffset.UtcNow);
                    if (wait > TimeSpan.FromSeconds(30))
                        throw new Block("WAIT Retry-After exceeds local retry budget");
                    if (wait > TimeSpan.Zero)
                        await (delay ?? Task.Delay)(wait.Value, cancellation);
                    else
                        await Pause(i);
                    continue;
                }

                await Success(response, cancellation);
                return JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellation))!;
            }
            catch (Exception e)when (e is HttpRequestException or OperationCanceledException && !cancellation.IsCancellationRequested)
            {
                if (i >= 3)
                    throw new Block("WAIT Dataverse read timed out or connection failed");
                await Pause(i);
            }
        }
    }

    static async Task Success(HttpResponseMessage r, CancellationToken cancellation)
    {
        if (r.IsSuccessStatusCode)
            return;
        var code = (int)r.StatusCode;
        var reason = code switch
        {
            400 => "BLOCKED check request and table metadata",
            401 or 403 => "BLOCKED INSUFFICIENT_PRIVILEGES check identity and roles",
            404 => "BLOCKED resource unavailable",
            409 or 412 => "CONFLICT re-read before writing",
            408 or 429 or >= 500 => "WAIT transient response",
            _ => "BLOCKED unexpected Dataverse response"
        };
        var odataCode = "";
        try
        {
            var body = await r.Content.ReadAsStringAsync(cancellation);
            if (!string.IsNullOrWhiteSpace(body) && body.TrimStart().StartsWith('{'))
            {
                var err = JsonNode.Parse(body)?["error"] as JsonObject;
                var rawCode = err?["code"]?.ToString() ?? "";
                if (Regex.IsMatch(rawCode, @"\A0x[0-9a-fA-F]{8}\z"))
                    odataCode = $" code={rawCode}";
                var rawMsg = err?["message"]?.ToString() ?? "";
                if (rawMsg.Contains("ConnectionAuthorizationFailed", StringComparison.Ordinal))
                    reason = "BLOCKED CONNECTION_AUTH_FAILED caller lacks permission on target connection (share connection with this identity or create it under the same identity)";
            }
        }
        catch (JsonException) { }

        var trace = r.Headers.TryGetValues("x-ms-service-request-id", out var values) && Guid.TryParse(values.FirstOrDefault(), out var guid) ? $" request={guid}" : "";
        throw new Block($"{reason} HTTP {code}{odataCode}{trace}");
    }

    public async Task<List<JsonNode>> Rows(string set, string select, string filter)
    {
        var url = Trusted($"{set}?$select={select}&$filter={Uri.EscapeDataString(filter)}");
        var expected = url.AbsolutePath;
        var seen = new HashSet<string>();
        var rows = new List<JsonNode>();
        while (true)
        {
            Check(url.AbsolutePath == expected && seen.Add(url.AbsoluteUri) && seen.Count <= 1000, "BLOCKED repeated, excessive or mismatched continuation");
            var page = await Get(url.AbsoluteUri);
            rows.AddRange(page["value"]!.AsArray().Select(n => n!));
            Check(rows.Count <= 100000, "BLOCKED result limit exceeded");
            if (page["@odata.nextLink"] is not JsonNode next)
                return rows;
            url = Trusted(next.GetValue<string>());
        }
    }

    // Never replay mutations. The caller reconciles uncertain outcomes by GUID.
    public Task Write(Guid id, object payload, string solution, string? etag)
        => Mutate("workflows",id,payload,solution,etag);

    internal async Task Mutate(string set, Guid id, object payload, string solution, string? etag)
    {
        Check(set is "workflows" or "connectionreferences","Unsupported write target");
        using var request = new HttpRequestMessage(etag == null ? HttpMethod.Post : HttpMethod.Patch, etag == null ? set : $"{set}({id})");
        request.Content = JsonContent.Create(payload);
        if (etag == null)
            request.Headers.Add("MSCRM.SolutionUniqueName", Key(solution));
        else
        {
            Check(etag != "*", "BLOCKED wildcard ETag");
            request.Headers.IfMatch.Add(System.Net.Http.Headers.EntityTagHeaderValue.Parse(etag));
        }

        try
        {
            using var response = await http.SendAsync(request, cancellation);
            if ((int)response.StatusCode >= 500 || (int)response.StatusCode == 408)
                throw new UncertainWrite();
            await Success(response, cancellation);
        }
        catch (Exception e)when (e is HttpRequestException or OperationCanceledException && !cancellation.IsCancellationRequested)
        {
            throw new UncertainWrite();
        }
    }
}

public sealed class UncertainWrite : Exception;
