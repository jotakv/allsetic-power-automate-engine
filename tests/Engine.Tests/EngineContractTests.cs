using System.Text.Json;
using Allsetic.PowerAutomate;
using Xunit;

public class EngineContractTests
{
    [Fact]
    public void EngineResultSerializesUnifiedFactoryEnvelope()
    {
        var result = new EngineResult
        {
            Success = true,
            ExitCode = 0,
            Operation = "validate",
            Environment = "DEV",
            RuntimeVerified = false,
            Dependencies = ["solution:CaseFlow"],
            Evidence = new() { ["flows"] = 5 },
            DurationMs = 35
        };

        using var doc = JsonDocument.Parse(result.ToJson());
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.True(root.GetProperty("success").GetBoolean());
        Assert.Equal(0, root.GetProperty("exitCode").GetInt32());
        Assert.Equal("validate", root.GetProperty("operation").GetString());
        Assert.Equal("allsetic-power-automate-engine", root.GetProperty("engine").GetString());
        Assert.Equal("DEV", root.GetProperty("environment").GetString());
        Assert.Equal(35, root.GetProperty("durationMs").GetInt64());
    }

    [Fact]
    public void EngineResultFromPlansMapsSummaryAndExitCodes()
    {
        var schema = Schema.Load("schemas/caseflow-epic05.yaml");
        var desired = FlowTemplateEngine.Compile(schema.Flows[0]);

        var plans = new[]
        {
            new Plan(desired, "CREATE", "new flow"),
            new Plan(desired, "UPDATE", "description"),
            new Plan(desired, "NO CHANGE", "aligned"),
            new Plan(desired, "CONFLICT", "duplicate")
        };

        var res = EngineResult.FromPlans("plan", "allsetic", "CaseFlow", plans, exitCode: 2, runtimeVerified: false, durationMs: 120, schemaPath: "schemas/caseflow-epic05.yaml");
        Assert.False(res.Success);
        Assert.Equal(2, res.ExitCode);
        Assert.Single(res.Summary.Created);
        Assert.Single(res.Summary.Updated);
        Assert.Single(res.Summary.Unchanged);
        Assert.Single(res.Summary.Blocked);
        Assert.Single(res.Warnings);

        using var doc = JsonDocument.Parse(res.ToJson());
        Assert.Equal(1, doc.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(2, doc.RootElement.GetProperty("exitCode").GetInt32());
        Assert.Equal("CaseFlow", doc.RootElement.GetProperty("evidence").GetProperty("solution").GetString());
    }
}
