using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Allsetic.PowerAutomate;

public sealed record RuntimeConnection(string Id, string Connector, string DisplayName, string Status);

public interface IConnectionProvider
{
    Task<List<RuntimeConnection>> List();
    Task CheckCreation();
    Task Create(ConnectionDefinition connection, CredentialProfile credentials);
}

public interface IPacRunner
{
    Task<string> Run(params string[] args);
}

public sealed class PacRunner(string path, CancellationToken cancel) : IPacRunner
{
    public async Task<string> Run(params string[] args)
    {
        Check(path == "pac" || Path.IsPathFullyQualified(path), "BLOCKED use an absolute PAC executable path");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        limit.CancelAfter(TimeSpan.FromSeconds(90));
        using var child = new Process
        {
            StartInfo = new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                RedirectStandardInput = true,
                CreateNoWindow = true
            }
        };
        var start = child.StartInfo;
        foreach (var arg in args) start.ArgumentList.Add(arg);
        foreach (var key in start.Environment.Keys.Where(k => k.StartsWith("ALLSETIC_", StringComparison.OrdinalIgnoreCase)).ToArray())
            start.Environment.Remove(key);
        try
        {
            if (!child.Start()) throw new Block("BLOCKED PAC unavailable");
        }
        catch (System.ComponentModel.Win32Exception) { throw new Block("BLOCKED install PAC or set PowerPlatform.PacPath"); }
        child.StandardInput.Close();
        try
        {
            var output = child.StandardOutput.ReadToEndAsync(limit.Token);
            var errors = child.StandardError.BaseStream.CopyToAsync(Stream.Null, limit.Token);
            await child.WaitForExitAsync(limit.Token);
            await errors;
            Check(child.ExitCode == 0, $"BLOCKED PAC exit {child.ExitCode}. Check version, profile and permissions");
            return await output;
        }
        catch (OperationCanceledException)
        {
            if (!child.HasExited) child.Kill(true);
            cancel.ThrowIfCancellationRequested();
            throw new Block("WAIT PAC timeout");
        }
    }
}

public sealed class PacProvider(Settings settings, IPacRunner runner) : IConnectionProvider
{
    PowerPlatformSettings Platform => settings.PowerPlatform;
    static JsonNode Parse(string value)
    {
        try
        {
            return JsonNode.Parse(value.Trim(), new JsonNodeOptions { PropertyNameCaseInsensitive = true },
             new JsonDocumentOptions { AllowDuplicateProperties = false }) ?? throw new Block("Empty PAC response");
        }
        catch (JsonException) { throw new Block("BLOCKED PAC requires structured JSON output"); }
    }

    async Task Identity()
    {
        Check(Guid.TryParse(Platform.EnvironmentId, out var env) && env != Guid.Empty &&
              Guid.TryParse(settings.Dataverse.OrganizationId, out var orgId) && orgId != Guid.Empty &&
              !string.IsNullOrWhiteSpace(Platform.PacIdentity), "BLOCKED configure EnvironmentId, OrganizationId and PacIdentity");
        var help = await runner.Run("help");
        Check(Regex.IsMatch(help, @"\b\d+\.\d+\.\d+") && help.Contains("connectivity"), "BLOCKED incompatible PAC. Use 2.17.1 or compatible");
        var who = Parse(await runner.Run("env", "who", "--environment", Platform.EnvironmentId, "--json"));
        if (who is JsonArray array) who = array.Single()!;
        // PAC releases may use spaced column names. Do not parse localized console text.
        var normalized = new JsonObject(new JsonNodeOptions { PropertyNameCaseInsensitive = true });
        foreach (var entry in who.AsObject())
            normalized.Add(entry.Key.Replace(" ", ""), entry.Value?.DeepClone());
        who = normalized;
        Check(Guid.TryParse((who["organizationId"] ?? who["orgId"])?.ToString(), out var actual) &&
              actual == Guid.Parse(settings.Dataverse.OrganizationId) &&
              (who["environmentId"] == null || Guid.Parse(who["environmentId"]!.ToString()) == env),
              "BLOCKED PAC organization or environment mismatch");
        Check(new[] { "userId", "userName", "userEmail", "email", "user", "applicationId" }.Any(k =>
            string.Equals(who[k]?.ToString(), Platform.PacIdentity, StringComparison.OrdinalIgnoreCase)),
            "BLOCKED PAC identity mismatch or unavailable");
    }

    public async Task<List<RuntimeConnection>> List()
    {
        await Identity();
        var result = Parse(await runner.Run("connectivity", "list-connections", "--environment", Platform.EnvironmentId, "--json"));
        if (result is JsonObject wrapper)
        {
            Check(wrapper["nextLink"] == null && wrapper["@odata.nextLink"] == null && wrapper["continuationToken"] == null,
                  "BLOCKED incomplete PAC inventory");
            result = wrapper["value"] ?? throw new Block("BLOCKED unknown PAC inventory");
        }
        return result.AsArray().Select(x => Decode(x!, Platform.EnvironmentId)).ToList();
    }

    internal static RuntimeConnection Decode(JsonNode item, string env)
    {
        var p = item["properties"] ?? item;
        var path = item["id"]?.ToString() ?? "";
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? After(string key)
        {
            var pos = Array.FindIndex(parts, v => v.Equals(key, StringComparison.OrdinalIgnoreCase));
            return pos >= 0 && pos + 1 < parts.Length ? parts[pos + 1] : null;
        }
        var actualEnv = After("environments") ?? p["environment"]?["name"]?.ToString();
        Check(actualEnv == null || actualEnv.Equals(env, StringComparison.OrdinalIgnoreCase), "BLOCKED foreign environment");
        var id = item["name"]?.ToString() ?? After("connections") ?? "";
        var api = (p["apiId"]?.ToString() ?? After("apis") ?? After("connectors") ?? "").Split('/').Last();
        Check(Regex.IsMatch(id, @"\A[A-Za-z0-9._-]{1,1000}\z") && api.Length > 0 &&
              (After("connections") == null || id == After("connections")) &&
              (After("apis") == null || string.Equals(api, After("apis"), StringComparison.OrdinalIgnoreCase)),
              "BLOCKED unverified PAC connection identifier or connector");
        var statuses = p["statuses"]?.AsArray();
        var status = statuses is { Count: > 0 }
            ? statuses.All(s => string.Equals(s?["status"]?.ToString(), "Connected", StringComparison.OrdinalIgnoreCase)) ? "Connected" : "UNHEALTHY"
            : p["status"]?.ToString();
        var safeStatus = status?.ToLowerInvariant() switch
        {
            null => "RUNTIME_UNVERIFIED",
            "connected" => "Connected",
            _ => "UNHEALTHY"
        };
        return new(id, Key(api), p["displayName"]?.ToString() ?? "", safeStatus);
    }

    public async Task CheckCreation()
    {
        Check(settings.Execution.AllowConnectionCreation && settings.Execution.AllowPacSecretArgument,
            "BLOCKED PAC requires explicit process argument exposure approval");
        var help = await runner.Run("connection", "create", "help");
        Check(new[] { "--environment", "--name", "--application-id", "--client-secret", "--tenant-id" }.All(help.Contains),
            "BLOCKED PAC connection creation unavailable");
    }

    public async Task Create(ConnectionDefinition c, CredentialProfile credentials)
    {
        settings.Execution.AuthorizeWrite();
        await Identity();
        await CheckCreation();
        Check(c.Connector == FlowTemplateEngine.Api && c.Authentication == "ServicePrincipal" && c.Deployment.CreateIfMissing,
              "BLOCKED creation policy");
        await runner.Run("connection", "create", "--environment", Platform.EnvironmentId,
            "--name", c.DisplayName, "--tenant-id", credentials.TenantId, "--application-id", credentials.ClientId,
            "--client-secret", credentials.Secret());
    }
}
