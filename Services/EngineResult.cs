using System.Text.Json.Serialization;

namespace Allsetic.PowerAutomate;

public sealed class EngineSummary
{
    public List<string> Created { get; set; } = [];
    public List<string> Updated { get; set; } = [];
    public List<string> Unchanged { get; set; } = [];
    public List<string> Failed { get; set; } = [];
    public List<string> Blocked { get; set; } = [];
}

public sealed class EngineResult
{
    public const string EngineName = "allsetic-power-automate-engine";
    public const string CurrentVersion = "1.1.0";

    public int SchemaVersion { get; set; } = 1;
    public bool Success { get; set; }
    public int ExitCode { get; set; }
    public string Operation { get; set; } = "";
    public string Engine { get; set; } = EngineName;
    public string EngineVersion { get; set; } = CurrentVersion;
    public string ExecutionId { get; set; } = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..4]}";
    public string Environment { get; set; } = "local";
    public bool RuntimeVerified { get; set; }
    public EngineSummary Summary { get; set; } = new();
    public List<string> Warnings { get; set; } = [];
    public List<string> Errors { get; set; } = [];
    public List<string> Dependencies { get; set; } = [];
    public Dictionary<string, object?> Evidence { get; set; } = [];
    public long DurationMs { get; set; }

    static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static EngineResult FromPlans(
        string operation,
        string environment,
        string solution,
        IEnumerable<Plan> plans,
        int exitCode,
        bool runtimeVerified,
        long durationMs,
        string? schemaPath = null)
    {
        var list = plans.ToList();
        var summary = new EngineSummary();
        var warnings = new List<string>();

        foreach (var p in list)
        {
            var label = p.Desired.Flow.Name;
            switch (p.Status)
            {
                case "CREATE":
                    summary.Created.Add(label);
                    break;
                case "UPDATE":
                    summary.Updated.Add(label);
                    warnings.Add($"{label}: requires --approve-updates");
                    break;
                case "NO CHANGE":
                    summary.Unchanged.Add(label);
                    break;
                default:
                    summary.Blocked.Add($"{p.Status}: {label}");
                    break;
            }
        }

        var evidence = new Dictionary<string, object?>
        {
            ["solution"] = solution,
            ["flows"] = JsonNode.Parse(Diagnostics.Json(list))
        };
        if (!string.IsNullOrWhiteSpace(schemaPath))
            evidence["schemaPath"] = schemaPath;

        return new EngineResult
        {
            Success = exitCode == 0,
            ExitCode = exitCode,
            Operation = operation,
            Environment = string.IsNullOrWhiteSpace(environment) ? "local" : environment,
            RuntimeVerified = runtimeVerified,
            Summary = summary,
            Warnings = warnings,
            Dependencies = string.IsNullOrWhiteSpace(solution) ? [] : [$"solution:{solution}"],
            Evidence = evidence,
            DurationMs = durationMs
        };
    }
}
