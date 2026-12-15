using Microsoft.Identity.Client;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace Allsetic.PowerAutomate;
public sealed class Settings
{
    public DataverseSettings Dataverse { get; set; } = new();
    public ExecutionSettings Execution { get; set; } = new();

    public PowerPlatformSettings PowerPlatform { get; set; } = new();
    public Dictionary<string,ConnectionProfile> ConnectionProfiles { get; set; } = new();
    public Dictionary<string,CredentialProfile> CredentialProfiles { get; set; } = new();

    public static Settings Load(string env)
    {
        Check(Regex.IsMatch(env, @"\A[A-Za-z0-9_-]+\z"), "Invalid environment alias");
        var path = env == "local" ? "appsettings.local.json" : $"environments/{env}.local.json";
        Check(File.Exists(path), "Missing private configuration for selected environment");
        var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path))!;
        var a = s.Dataverse.Authentication;
        a.ClientSecret = Environment.GetEnvironmentVariable("ALLSETIC_CLIENT_SECRET") ?? a.ClientSecret;
        a.ClientId = Environment.GetEnvironmentVariable("ALLSETIC_CLIENT_ID") ?? a.ClientId;
        a.TenantId = Environment.GetEnvironmentVariable("ALLSETIC_TENANT_ID") ?? a.TenantId;
        return s;
    }
}

public class ExecutionSettings
{
    public string EnvironmentType { get; set; } = "";

    public void AuthorizeWrite() => Check(AllowDevWrites && EnvironmentType == "Development" && !AllowDestructiveChanges && RequireUpdateApproval, "BLOCKED check Development, AllowDevWrites and mandatory safety policies");
    public bool AllowConnectionCreation { get; set; }
    public bool AllowConnectionReferenceCreation { get; set; }
    public bool AllowConnectionReferenceUpdates { get; set; }
    public bool AllowConnectionRebinding { get; set; }
    public bool AllowPacSecretArgument { get; set; }
    public bool AllowDevWrites { get; set; }
    public bool AllowFlowActivation { get; set; }
    public bool RequireUpdateApproval { get; set; } = true;
    public bool AllowDestructiveChanges { get; set; }
}

public class DataverseSettings
{
    public string EnvironmentUrl { get; set; } = "";
    public string EnvironmentName { get; set; } = "";
    public string Solution { get; set; } = "";
    public string OrganizationId { get; set; } = "";
    public AuthenticationSettings Authentication { get; set; } = new();
}

public class AuthenticationSettings
{
    public string Mode { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
}

public static class DataverseConnection
{
    public static async Task<HttpClient> Open(DataverseSettings s, CancellationToken cancellation = default)
    {
        var url = s.EnvironmentUrl.TrimEnd('/');
        Check(Regex.IsMatch(url, @"\Ahttps://[a-zA-Z0-9-]+\.crm[0-9]*\.dynamics\.com\z"), "Expected Dataverse commercial HTTPS origin");
        var a = s.Authentication;
        Check(Guid.TryParse(a.ClientId, out _) && Guid.TryParse(a.TenantId, out _), "Check tenant and client GUIDs");
        var authority = "https://login.microsoftonline.com/" + Guid.Parse(a.TenantId);
        AuthenticationResult token = a.Mode switch
        {
            "ClientSecret" when !string.IsNullOrWhiteSpace(a.ClientSecret) => await ConfidentialClientApplicationBuilder.Create(a.ClientId).WithAuthority(authority).WithClientSecret(a.ClientSecret).Build().AcquireTokenForClient([url + "/.default"]).ExecuteAsync(cancellation),
            "Interactive" or "InteractiveOAuth" => await PublicClientApplicationBuilder.Create(a.ClientId).WithAuthority(authority).WithRedirectUri("http://localhost").Build().AcquireTokenInteractive([url + "/user_impersonation"]).WithUseEmbeddedWebView(false).ExecuteAsync(cancellation),
            _ => throw new Block("Check Authentication.Mode and credentials")};
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            Timeout = TimeSpan.FromSeconds(45),
            BaseAddress = new Uri(url + "/api/data/v9.2/")
        };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        client.DefaultRequestHeaders.Add("OData-Version", "4.0");
        return client;
    }
}
