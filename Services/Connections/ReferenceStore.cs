using System.Security.Cryptography;
using System.Text;
namespace Allsetic.PowerAutomate;

public record RefPlan(ReferenceDefinition Definition, string Status, Guid Id = default, string? Etag = null, string Detail = "");

public sealed class ReferenceStore(DataverseApi api, Settings settings, Scope scope)
{
    const string Fields = "connectionreferenceid,connectionreferencelogicalname,connectionreferencedisplayname,description,connectorid,connectionid,statecode,ismanaged,_ownerid_value";
    readonly string solution = settings.Dataverse.Solution;

    public async Task<string> Prefix()
    {
        var publisher = await api.Get($"publishers({scope.Publisher})?$select=customizationprefix");
        return Key(publisher["customizationprefix"]!.ToString()) + "_";
    }

    async Task<JsonNode?> Find(string logical)
    {
        var rows = await api.Rows("connectionreferences", Fields, $"connectionreferencelogicalname eq '{Key(logical)}'");
        Check(rows.Count <= 1, "CONFLICT ambiguous reference");
        return rows.SingleOrDefault();
    }

    async Task<int> Membership(Guid id, bool exclusive)
    {
        var links = await api.Rows("solutioncomponents", "_solutionid_value,componenttype", $"objectid eq {id}");
        var target = links.Where(x => Guid.Parse(x["_solutionid_value"]!.ToString()) == scope.Id).ToArray();
        Check(target.Length == 1, "CONFLICT WRONG_SOLUTION or partial association. Inspect before retry");
        int type = target[0]["componenttype"]!.GetValue<int>();
        Check(type > 0, "BLOCKED unknown solution component type");
        if (exclusive)
            foreach (var link in links)
            {
                var other = Guid.Parse(link["_solutionid_value"]!.ToString());
                if (other == scope.Id) continue;
                var record = await api.Get($"solutions({other})?$select=uniquename");
                Check(record["uniquename"]?.ToString().ToLowerInvariant() is "active" or "default", "BLOCKED shared solution component");
            }
        return type;
    }

    public async Task<object> Inspect(string logical)
    {
        var row = await Find(logical) ?? throw new Block("MISSING reference");
        var id = Guid.Parse(row["connectionreferenceid"]!.ToString());
        var type = await Membership(id, false);
        return new
        {
            logical,
            id,
            componentType = type,
            managed = row["ismanaged"]!.GetValue<bool>(),
            connector = ConnectorCatalog.Modes.Keys.FirstOrDefault(k => string.Equals(row["connectorid"]?.ToString(), "/providers/Microsoft.PowerApps/apis/" + k, StringComparison.OrdinalIgnoreCase)),
            bound = !string.IsNullOrWhiteSpace(row["connectionid"]?.ToString()),
            runtime = "UNVERIFIED"
        };
    }

    public async Task<RefPlan> Plan(ReferenceDefinition r, string? connectionId, string prefix)
    {
        Check(r.LogicalName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase), "BLOCKED publisher prefix mismatch");
        var row = await Find(r.LogicalName);
        if (row == null)
        {
            Check(!scope.Managed && r.Deployment.AllowCreate && settings.Execution.AllowConnectionReferenceCreation,
                "BLOCKED MISSING reference or creation disabled");
            return new(r, "CREATE");
        }
        Check(row["connectionreferencelogicalname"]?.ToString() == r.LogicalName, "CONFLICT logical name mismatch");
        Check(row["statecode"]?.ToString() == "0" &&
              string.Equals(row["connectorid"]?.ToString(), ConnectorCatalog.ApiId(r.Connector), StringComparison.OrdinalIgnoreCase),
              "CONFLICT inactive reference or wrong connector");
        var id = Guid.Parse(row["connectionreferenceid"]!.ToString());
        var bound = row["connectionid"]?.ToString();
        bool rebind = connectionId == null || string.IsNullOrWhiteSpace(bound) || bound != connectionId;
        bool edit = row["connectionreferencedisplayname"]?.ToString() != r.DisplayName ||
            (r.Description != null && (row["description"]?.ToString() ?? "") != r.Description);
        int type = await Membership(id, rebind || edit);
        if (!rebind && !edit) return new(r, "NO CHANGE", id);
        Check(!scope.Managed && row["ismanaged"]?.GetValue<bool>() == false &&
              Guid.TryParse(row["_ownerid_value"]?.ToString(), out var owner) && owner == scope.User,
              "BLOCKED managed or foreign reference");
        var target = Uri.EscapeDataString(JsonSerializer.Serialize(new Dictionary<string, string> { { "@odata.id", $"connectionreferences({id})" } }));
        var rights = await api.Get($"systemusers({scope.User})/Microsoft.Dynamics.CRM.RetrievePrincipalAccess(Target=@p)?@p={target}");
        Check(rights["AccessRights"]?.ToString().Contains("WriteAccess") == true, "BLOCKED reference write access required");
        var tag = row["@odata.etag"]?.ToString();
        Check(!string.IsNullOrWhiteSpace(tag) && tag != "*", "BLOCKED missing reference ETag");
        var meta = await api.Get("EntityDefinitions(LogicalName='connectionreference')?$select=IsOptimisticConcurrencyEnabled");
        Check(meta["IsOptimisticConcurrencyEnabled"]?.GetValue<bool>() == true, "BLOCKED reference concurrency unsupported");
        if (rebind)
        {
            var deps = await api.Get($"RetrieveDependentComponents(ObjectId={id},ComponentType={type})");
            Check(deps["@odata.nextLink"] == null && deps["value"] is JsonArray, "BLOCKED incomplete impact");
            var impacted = deps["value"]!.AsArray();
            if (impacted.Count > 0)
            {
                var guids = impacted.Select(x => Guid.TryParse(x?["dependentcomponentobjectid"]?.ToString(), out var d) ? d.ToString() : "unknown");
                throw new Block($"BLOCKED REBIND dependent components ({impacted.Count}): {string.Join(",", guids.Take(20))}");
            }
            Check(settings.Execution.AllowConnectionRebinding && r.Deployment.AllowRebind, "BLOCKED REBIND disabled");
        }
        if (edit) Check(settings.Execution.AllowConnectionReferenceUpdates && r.Deployment.AllowUpdate, "BLOCKED metadata updates disabled");
        return new(r, rebind ? "REBIND" : "UPDATE", id, tag, edit ? "metadata" : "no dependent components reported");
    }

    public async Task Apply(RefPlan p, string connectionId, string prefix, bool updates, bool rebind)
    {
        settings.Execution.AuthorizeWrite();
        var r = p.Definition;
        Check(await Plan(r, connectionId, prefix) == p, "CONFLICT reference changed since plan");
        if (p.Status == "NO CHANGE") return;
        Check(p.Status is "CREATE" or "REBIND" or "UPDATE", "BLOCKED invalid reference operation");
        Check(p.Status != "REBIND" || rebind, "BLOCKED --approve-connection-rebind required");
        Check(p.Detail != "metadata" || updates, "BLOCKED --approve-updates required");
        var body = new JsonObject();
        var id = p.Id;
        if (p.Status == "CREATE")
        {
            // Stable client-assigned key only at write time. Duplicate requests hit the same primary key.
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"ALLSETIC/connectionreference/{scope.Id}/{r.LogicalName.ToLowerInvariant()}"));
            id = new Guid(bytes.AsSpan(0, 16));
            body["connectionreferenceid"] = id;
            body["connectionreferencelogicalname"] = r.LogicalName;
            body["connectorid"] = ConnectorCatalog.ApiId(r.Connector);
        }
        if (p.Status == "CREATE" || p.Detail == "metadata")
        {
            body["connectionreferencedisplayname"] = r.DisplayName;
            if (r.Description != null) body["description"] = r.Description;
        }
        if (p.Status is "CREATE" or "REBIND") body["connectionid"] = connectionId;
        try { await api.Mutate("connectionreferences", id, body, solution, p.Etag); }
        catch (UncertainWrite) { Console.Error.WriteLine("WAIT reconciling reference without replay"); }
        for (int i = 0; i < 4; i++)
        {
            if (i > 0) await api.Pause(i - 1);
            try
            {
                var result = await Plan(r, connectionId, prefix);
                if (result.Status == "NO CHANGE" && result.Id == id) return;
            }
            catch (Block e) when (i < 3 && e.Message.Contains("partial association")) { }
        }
        throw new Block("WAIT reference not confirmed. Inspect association and binding before retry");
    }
}
