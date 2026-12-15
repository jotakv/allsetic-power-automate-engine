global using System.Text.Json;
global using System.Text.Json.Nodes;
global using static Allsetic.PowerAutomate.Guard;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Allsetic.PowerAutomate;
public class Block(string reason) : Exception(reason);
public static class Guard
{
    public static void Check(bool valid, string message)
    {
        if (!valid)
            throw new Block(message);
    }

    public static string Key(string value)
    {
        Check(value != null && Regex.IsMatch(value, @"\A[A-Za-z][A-Za-z0-9_]{0,99}\z"), "Invalid identifier");
        return value!;
    }

    public static string FilterExpression(string value)
    {
        Check(value != null && Regex.IsMatch(value, @"\A[A-Za-z0-9_ ()=<>!'.,\-]{1,250}\z") && !value.Contains("--") && !value.Contains("/*"), "Invalid filter expression");
        var depth = 0;
        var inQuote = false;
        foreach (var ch in value!)
        {
            if (ch == '\'')
                inQuote = !inQuote;
            else if (!inQuote)
            {
                if (ch == '(')
                    depth++;
                else if (ch == ')')
                    Check(--depth >= 0, "Unbalanced parentheses in filter expression");
            }
        }

        Check(!inQuote && depth == 0, "Unbalanced quotes or parentheses in filter expression");
        return value;
    }
}

public sealed class Flow
{
    public string Name { get; set; } = "";
    public string Id { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Description { get; set; } = "";
    public string Type { get; set; } = "";
    public string Profile { get; set; } = "dataverse-list-rows";
    public string Template { get; set; } = "";
    public Params Parameters { get; set; } = new();
    public Dictionary<string, Ref> ConnectionReferences { get; set; } = new();
    public Policy Activation { get; set; } = new();
    public Options Deployment { get; set; } = new();
    public string[] EnvironmentVariables { get; set; } = [];
    public string[] ForbiddenColumns { get; set; } = [];
    public Deps Dependencies { get; set; } = new();

    [YamlIgnore]
    public Guid WorkflowId => Guid.Parse(Id);

    [YamlIgnore]
    public string Logical => ConnectionLogical("dataverse");

    public string ConnectionLogical(string key) => ConnectionReferences.TryGetValue(key, out var r) ? r.LogicalName : throw new Block($"Missing connection reference '{key}'");

    public class Ref
    {
        public string Reference { get; set; } = "";
        public string LogicalName { get; set; } = "";
    }

    public class Params
    {
        public string EntityName { get; set; } = "";
        public string Select { get; set; } = "";
        public int? Top { get; set; }
        public string TriggerEntity { get; set; } = "";
        public string TriggerFilterAttributes { get; set; } = "";
        public string TriggerFilterExpression { get; set; } = "";
        public string CustomApiName { get; set; } = "";
        public string TemplateCode { get; set; } = "";
    }

    public class Policy
    {
        public string DesiredState { get; set; } = "disabled";
    }

    public class Options
    {
        public bool AllowCreate { get; set; }
        public bool AllowUpdate { get; set; }
    }

    public class Deps
    {
        public List<EntityDep> Entities { get; set; } = [];
        public List<KeyDep> AlternateKeys { get; set; } = [];
        public string[] CustomApis { get; set; } = [];
    }

    public class EntityDep
    {
        public string EntitySet { get; set; } = "";
        public string[] Columns { get; set; } = [];
        public bool RequireWrite { get; set; }
    }

    public class KeyDep
    {
        public string Entity { get; set; } = "";
        public string Key { get; set; } = "";
    }
}

public class Schema
{
    public int Version { get; set; }
    public Target Solution { get; set; } = new();

    public class Target
    {
        public string Name { get; set; } = "";
    }

    public List<ConnectionDefinition> Connections { get; set; } = [];
    public List<ReferenceDefinition> ConnectionReferences { get; set; } = [];
    public List<Flow> Flows { get; set; } = [];

    public static Schema Load(string path)
    {
        var s = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).WithDuplicateKeyChecking().Build().Deserialize<Schema>(File.ReadAllText(path));
        DependencySet.Bind(s);
        Key(s.Solution.Name);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<Guid>();
        foreach (var f in s.Flows)
        {
            Check(names.Add(Key(f.Name)) && Guid.TryParseExact(f.Id, "D", out var id) && id != Guid.Empty && ids.Add(id), "Duplicate name or invalid/duplicate workflow GUID");
            Check(!string.IsNullOrWhiteSpace(f.DisplayName) && f.DisplayName == f.DisplayName.Trim() && f.DisplayName.Length <= 100 && !f.DisplayName.Any(char.IsControl) && labels.Add(f.DisplayName), "Invalid or duplicate displayName");
            var profile = FlowTemplateRegistry.For(f);
            Check(f.Type is "instant" or "automated" && f.Type == profile.ExpectedType && f.Activation.DesiredState == "disabled", "Unsupported flow type or non-disabled activation baseline");
            Check(f.ConnectionReferences.Count == profile.RequiredConnections.Count && profile.RequiredConnections.Keys.All(k => f.ConnectionReferences.ContainsKey(k)), "Connection references do not match profile requirements");
            foreach (var pair in f.ConnectionReferences)
            {
                Key(pair.Key);
                Key(pair.Value.LogicalName);
            }

            foreach (var variable in f.EnvironmentVariables)
                Key(variable);
            foreach (var col in f.ForbiddenColumns)
                Key(col);
            foreach (var entity in f.Dependencies.Entities)
            {
                Key(entity.EntitySet);
                foreach (var col in entity.Columns)
                    Key(col);
            }

            foreach (var key in f.Dependencies.AlternateKeys)
            {
                Key(key.Entity);
                Key(key.Key);
            }

            foreach (var apiName in f.Dependencies.CustomApis)
                Key(apiName);
            Check(f.Parameters.Top is null or >= 1 and <= 5000, "Invalid top");
            if (f.Parameters.EntityName != "")
                Key(f.Parameters.EntityName);
            if (f.Parameters.Select != "")
                foreach (var field in f.Parameters.Select.Split(','))
                    Key(field);
            if (f.Parameters.TriggerEntity != "")
                Key(f.Parameters.TriggerEntity);
            if (f.Parameters.TriggerFilterAttributes != "")
                foreach (var field in f.Parameters.TriggerFilterAttributes.Split(','))
                    Key(field);
            if (f.Parameters.TriggerFilterExpression != "")
                FilterExpression(f.Parameters.TriggerFilterExpression);
            if (f.Parameters.CustomApiName != "")
                Key(f.Parameters.CustomApiName);
            if (f.Parameters.TemplateCode != "")
                Key(f.Parameters.TemplateCode);
            profile.ValidateSchema(f);
        }

        return s;
    }
}

public record Desired(Flow Flow, JsonNode Data);
public static class FlowTemplateEngine
{
    public const string Api = "shared_commondataserviceforapps";
    public const string Connector = "/providers/Microsoft.PowerApps/apis/" + Api;
    public const string Office365Api = "shared_office365";
    public const string Office365Connector = "/providers/Microsoft.PowerApps/apis/" + Office365Api;
    public static readonly HashSet<string> AllowedConnectors = new(StringComparer.OrdinalIgnoreCase) { Connector, Office365Connector };
    public static JsonNode Inputs(JsonNode data) => data["properties"]!["definition"]!["actions"]!["List_rows"]!["inputs"]!["parameters"]!;

    public static JsonNode LoadContract(string logicalName)
    {
        using var stream = typeof(Flow).Assembly.GetManifestResourceStream(logicalName);
        Check(stream != null, $"Missing embedded contract '{logicalName}'");
        return JsonNode.Parse(stream!, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })!;
    }

    public static Desired Compile(Flow f)
    {
        Check(Regex.IsMatch(f.Template, @"\Atemplates/[a-zA-Z0-9_-]+\.json\z"), "Invalid template path");
        Check(File.Exists(f.Template) && new FileInfo(f.Template).LinkTarget == null && new DirectoryInfo("templates").LinkTarget == null, "Missing template or link not allowed");
        var data = JsonNode.Parse(File.ReadAllText(f.Template), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })!;
        TemplateSanitizer.Validate(data, allowBoundLogicalName: false);
        FlowTemplateRegistry.ValidateGraph(data);
        FlowTemplateRegistry.For(f).Bind(f, data);
        TemplateSanitizer.Validate(data, allowBoundLogicalName: true);
        return new(f, data);
    }

    static JsonNode? Sort(JsonNode? n) => n switch
    {
        JsonObject o => new JsonObject(o.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => KeyValuePair.Create(x.Key, Sort(x.Value)))),
        JsonArray a => new JsonArray(a.Select(Sort).ToArray()),
        _ => n?.DeepClone()};
    public static string Hash(JsonNode data) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Sort(data)!.ToJsonString())));
}
