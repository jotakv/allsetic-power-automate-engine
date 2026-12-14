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

    [YamlIgnore]
    public Guid WorkflowId => Guid.Parse(Id);

    [YamlIgnore]
    public string Logical => ConnectionReferences["dataverse"].LogicalName;

    public class Ref
    {
        public string LogicalName { get; set; } = "";
    }

    public class Params
    {
        public string EntityName { get; set; } = "";
        public string Select { get; set; } = "";
        public int? Top { get; set; }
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
}

public class Schema
{
    public int Version { get; set; }
    public Target Solution { get; set; } = new();

    public class Target
    {
        public string Name { get; set; } = "";
    }

    public List<Flow> Flows { get; set; } = [];

    public static Schema Load(string path)
    {
        var s = new DeserializerBuilder().WithNamingConvention(CamelCaseNamingConvention.Instance).WithDuplicateKeyChecking().Build().Deserialize<Schema>(File.ReadAllText(path));
        Check(s.Version == 1 && s.Flows.Count > 0, "Expected version 1 and flows");
        Key(s.Solution.Name);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<Guid>();
        foreach (var f in s.Flows)
        {
            Check(names.Add(Key(f.Name)) && Guid.TryParseExact(f.Id, "D", out var id) && id != Guid.Empty && ids.Add(id), "Duplicate name or invalid/duplicate workflow GUID");
            Check(!string.IsNullOrWhiteSpace(f.DisplayName) && f.DisplayName == f.DisplayName.Trim() && f.DisplayName.Length <= 100 && !f.DisplayName.Any(char.IsControl) && labels.Add(f.DisplayName), "Invalid or duplicate displayName");
            Check(f.Type == "instant" && f.Activation.DesiredState == "disabled", "Only instant flows with disabled baseline supported");
            Check(f.ConnectionReferences.Count == 1 && f.ConnectionReferences.ContainsKey("dataverse"), "Expected dataverse reference");
            Key(f.Logical);
            foreach (var variable in f.EnvironmentVariables)
                Key(variable);
            Check(f.Parameters.Top is null or >= 1 and <= 5000, "Invalid top");
            if (f.Parameters.EntityName != "")
                Key(f.Parameters.EntityName);
            if (f.Parameters.Select != "")
                foreach (var field in f.Parameters.Select.Split(','))
                    Key(field);
        }

        return s;
    }
}

public record Desired(Flow Flow, JsonNode Data);
public static class FlowTemplateEngine
{
    public const string Api = "shared_commondataserviceforapps";
    public const string Connector = "/providers/Microsoft.PowerApps/apis/" + Api;
    public static JsonNode Inputs(JsonNode data) => data["properties"]!["definition"]!["actions"]!["List_rows"]!["inputs"]!["parameters"]!;
    public static Desired Compile(Flow f)
    {
        Check(Regex.IsMatch(f.Template, @"\Atemplates/[a-zA-Z0-9_-]+\.json\z"), "Invalid template path");
        Check(File.Exists(f.Template) && new FileInfo(f.Template).LinkTarget == null && new DirectoryInfo("templates").LinkTarget == null, "Missing template or link not allowed");
        var data = JsonNode.Parse(File.ReadAllText(f.Template), documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })!;
        FlowTemplateRegistry.ValidateGraph(data);
        FlowTemplateRegistry.For(f).Bind(f, data);
        return new(f, data);
    }

    static JsonNode? Sort(JsonNode? n) => n switch
    {
        JsonObject o => new JsonObject(o.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => KeyValuePair.Create(x.Key, Sort(x.Value)))),
        JsonArray a => new JsonArray(a.Select(Sort).ToArray()),
        _ => n?.DeepClone()};
    public static string Hash(JsonNode data) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Sort(data)!.ToJsonString())));
}
