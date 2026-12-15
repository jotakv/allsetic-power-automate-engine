using System.Text.RegularExpressions;
namespace Allsetic.PowerAutomate;

public sealed class ConnectionDefinition
{
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Connector { get; set; } = "";
    public string Authentication { get; set; } = "";
    public string ConnectionProfile { get; set; } = "";
    public string CredentialProfile { get; set; } = "";
    public Policy Deployment { get; set; } = new();
    public sealed class Policy
    {
        public bool CreateIfMissing { get; set; }
        public bool ReuseExisting { get; set; } = true;
    }
}

public sealed class ReferenceDefinition
{
    public string Name { get; set; } = "";
    public string LogicalName { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? Description { get; set; }
    public string Connector { get; set; } = "";
    public string Connection { get; set; } = "";
    public Policy Deployment { get; set; } = new();
    public sealed class Policy
    {
        public bool AllowCreate { get; set; }
        public bool AllowUpdate { get; set; }
        public bool AllowRebind { get; set; }
    }
}

public sealed class PowerPlatformSettings
{
    public string EnvironmentId { get; set; } = "";
    public string PacPath { get; set; } = "pac";
    public string PacIdentity { get; set; } = "";
}

public sealed class ConnectionProfile
{
    public string Connector { get; set; } = "";
    public string ConnectionId { get; set; } = "";
}

public sealed class CredentialProfile
{
    public string Authentication { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecretEnvironmentVariable { get; set; } = "";
    public string Secret()
    {
        Check(Authentication == "ServicePrincipal" && Guid.TryParse(TenantId, out var t) && t != Guid.Empty &&
              Guid.TryParse(ClientId, out var c) && c != Guid.Empty &&
              Regex.IsMatch(ClientSecretEnvironmentVariable, @"\AALLSETIC_RUNTIME_[A-Z0-9_]+\z"), "BLOCKED invalid runtime profile");
        var value = Environment.GetEnvironmentVariable(ClientSecretEnvironmentVariable);
        Check(!string.IsNullOrWhiteSpace(value), "BLOCKED missing runtime secret");
        return value!;
    }
}

public static class ConnectorCatalog
{
    public static readonly Dictionary<string, string> Modes = new()
    {
        [FlowTemplateEngine.Api] = "Existing, ServicePrincipal (PAC)",
        [FlowTemplateEngine.Office365Api] = "Existing, MANUAL CONSENT REQUIRED",
        ["shared_teams"] = "UNSUPPORTED",
        ["shared_sharepointonline"] = "UNSUPPORTED",
        ["shared_sql"] = "UNSUPPORTED",
        ["shared_keyvault"] = "UNSUPPORTED",
        ["shared_servicebus"] = "UNSUPPORTED"
    };
    public static string ApiId(string key)
    {
        Check(Modes.TryGetValue(key, out var mode) && mode != "UNSUPPORTED", "UNSUPPORTED connector");
        return "/providers/Microsoft.PowerApps/apis/" + key;
    }
}

public sealed record DependencySet(List<ConnectionDefinition> Connections, List<ReferenceDefinition> References)
{
    static bool Profile(string key) => Regex.IsMatch(key, @"\A[A-Za-z][A-Za-z0-9_-]{0,99}\z");
    static bool Label(string value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 100 && !value.Any(char.IsControl) && value.Trim() == value;
    public static void Bind(Schema schema)
    {
        var cs = schema.Connections;
        var rs = schema.ConnectionReferences;
        Check(schema.Version == 2 ? cs.Count > 0 : schema.Version == 1 && cs.Count == 0 && rs.Count == 0 && schema.Flows.Count > 0,
            "Expected v1 flows or v2 connections");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in cs)
        {
            Check(names.Add(Key(c.Name)), "Duplicate connection");
            ConnectorCatalog.ApiId(c.Connector);
            Check(c.Authentication switch
            {
                "Existing" => Profile(c.ConnectionProfile) && c.CredentialProfile == "" && !c.Deployment.CreateIfMissing && c.Deployment.ReuseExisting,
                "ServicePrincipal" => c.Connector == FlowTemplateEngine.Api && Profile(c.CredentialProfile) &&
                    (c.ConnectionProfile == "" || Profile(c.ConnectionProfile)) && Label(c.DisplayName) && labels.Add(c.DisplayName),
                "Interactive" => c.CredentialProfile == "" && c.ConnectionProfile == "",
                _ => false
            }, "Invalid connection authentication, profile or deployment policy");
        }
        names.Clear();
        var logical = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in rs)
        {
            Check(names.Add(Key(r.Name)) && logical.Add(Key(r.LogicalName)) && Label(r.DisplayName), "Invalid or duplicate reference");
            Check(cs.Any(c => c.Name == r.Connection && c.Connector == r.Connector), "Missing or incompatible connection");
        }
        foreach (var f in schema.Flows)
            foreach (var (alias, link) in f.ConnectionReferences)
            {
                if (link.Reference == "")
                {
                    Check(!logical.Contains(link.LogicalName), "Use reference for a declared dependency");
                    continue;
                }
                var r = rs.SingleOrDefault(x => x.Name == link.Reference);
                Check(link.LogicalName == "" && r != null && FlowTemplateRegistry.For(f).RequiredConnections.TryGetValue(alias, out var id)
                    && ConnectorCatalog.ApiId(r.Connector) == id, "Missing, ambiguous or incompatible flow dependency");
                link.LogicalName = r!.LogicalName;
            }
    }

    public static DependencySet Select(Schema schema, IEnumerable<Desired> flows, bool filtered)
    {
        if (!filtered) return new(schema.Connections, schema.ConnectionReferences);
        var names = flows.SelectMany(x => x.Flow.ConnectionReferences.Values.Select(v => v.Reference)).ToHashSet();
        var refs = schema.ConnectionReferences.Where(r => names.Contains(r.Name)).ToList();
        return new(schema.Connections.Where(c => refs.Any(r => r.Connection == c.Name)).ToList(), refs);
    }
}
