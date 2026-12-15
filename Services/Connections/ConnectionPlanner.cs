using System.Security.Cryptography;
using System.Text;

namespace Allsetic.PowerAutomate;

public record ConnectionPlan(ConnectionDefinition Definition, string Status, string? Id);
public sealed class ConnectionPlanner(Settings settings, IConnectionProvider provider, string stateRoot = ".allsetic-state")
{
    // Receipt is local to the deployment worker. Never infer ownership from a display name alone.
    string Receipt(ConnectionDefinition c)
    {
        Check(settings.CredentialProfiles.TryGetValue(c.CredentialProfile, out var runtime) &&
            runtime.Authentication == "ServicePrincipal" && Guid.TryParse(runtime.TenantId, out _) && Guid.TryParse(runtime.ClientId, out _),
            "BLOCKED invalid credential profile");
        var key = $"{settings.Dataverse.OrganizationId}/{settings.PowerPlatform.EnvironmentId}/{c.Connector}/{c.Name}/{runtime!.TenantId}/{runtime.ClientId}".ToLowerInvariant();
        return Path.Combine(stateRoot, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))) + ".id");
    }

    static RuntimeConnection Verify(ConnectionDefinition c, string id, List<RuntimeConnection> inventory)
    {
        var matches = inventory.Where(x => x.Id == id).ToList();
        Check(matches.Count == 1, "CONFLICT missing or ambiguous connection ID");
        var found = matches.Single();
        Check(found.Connector == c.Connector && (found.Status == "RUNTIME_UNVERIFIED" || found.Status.Equals("Connected", StringComparison.OrdinalIgnoreCase)),
            "BLOCKED incompatible or unhealthy connection");
        return found;
    }

    CredentialProfile Credentials(ConnectionDefinition c)
    {
        Check(settings.CredentialProfiles.ContainsKey(c.CredentialProfile), "BLOCKED runtime profile missing");
        var cred = settings.CredentialProfiles[c.CredentialProfile];
        _ = cred.Secret();
        return cred;
    }

    public async Task<ConnectionPlan> Plan(ConnectionDefinition c, List<RuntimeConnection> inventory)
    {
        if (c.Authentication == "Interactive") throw new Block("MANUAL CONSENT REQUIRED. Configure an existing connection");
        if (c.ConnectionProfile != "")
        {
            Check(settings.ConnectionProfiles.TryGetValue(c.ConnectionProfile, out var profile) &&
                profile.Connector == c.Connector && !string.IsNullOrWhiteSpace(profile.ConnectionId) && c.Deployment.ReuseExisting,
                "BLOCKED missing or invalid connection profile");
            return new(c, "REUSE", Verify(c, profile!.ConnectionId, inventory).Id);
        }

        Check(c.Authentication == "ServicePrincipal" && c.Connector == FlowTemplateEngine.Api, "UNSUPPORTED creation mode");
        var path = Receipt(c);
        if (File.Exists(path))
        {
            var id = File.ReadAllText(path);
            Check(id != "", "WAIT previous PAC creation uncertain. Inspect and pin the ID in a private profile");
            return new(c, "NO CHANGE", Verify(c, id, inventory).Id);
        }
        Check(!inventory.Any(x => x.Connector == c.Connector && x.DisplayName.Equals(c.DisplayName, StringComparison.OrdinalIgnoreCase)),
            "CONFLICT name collision. Pin a verified connection ID");
        Check(c.Deployment.CreateIfMissing && settings.Execution.AllowConnectionCreation, "BLOCKED missing connection or creation disabled");
        await provider.CheckCreation();
        _ = Credentials(c);
        return new(c, "CREATE", null);
    }

    public async Task<string> Apply(ConnectionPlan plan, CancellationToken cancel)
    {
        var c = plan.Definition;
        var before = await provider.List();
        Check(await Plan(c, before) == plan, "CONFLICT connection changed");
        if (plan.Id != null) return plan.Id;
        settings.Execution.AuthorizeWrite();
        var cred = Credentials(c);
        Directory.CreateDirectory(stateRoot);
        await using var marker = new FileStream(Receipt(c), FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try { await provider.Create(c, cred); }
        catch (Block)
        {
            // A failed command cannot prove that a concurrent creation belongs to this caller.
            var observed = await provider.List();
            var count = observed.Count(x => x.Connector == c.Connector && !before.Any(b => b.Id == x.Id));
            throw new Block($"WAIT PAC outcome uncertain ({count} new candidates). Inspect before pinning an ID. Automatic replay disabled");
        }
        for (int i = 0; i < 4; i++)
        {
            if (i > 0) await Task.Delay(TimeSpan.FromSeconds(i), cancel);
            var inventory = await provider.List();
            var added = inventory.Where(x => x.Connector == c.Connector && x.DisplayName == c.DisplayName &&
                !before.Any(b => b.Id == x.Id)).ToList();
            Check(added.Count <= 1, "CONFLICT ambiguous new connection");
            if (added.Count == 1)
            {
                var id = Verify(c, added.Single().Id, inventory).Id;
                await marker.WriteAsync(Encoding.UTF8.GetBytes(id), cancel);
                marker.Flush(true);
                return id;
            }
        }
        throw new Block("WAIT PAC creation not confirmed. Inspect and pin the real ID");
    }
}
