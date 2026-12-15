using Allsetic.PowerAutomate;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

public sealed class PacTests
{
    readonly Settings cfg = new()
    {
        PowerPlatform = new() { EnvironmentId = Guid.NewGuid().ToString(), PacIdentity = "test@example.invalid" },
        Dataverse = new() { OrganizationId = Guid.NewGuid().ToString() },
        Execution = new() { EnvironmentType = "Development", AllowDevWrites = true, AllowConnectionCreation = true }
    };
    sealed class Runner(Settings settings, string mode = "") : IPacRunner
    {
        public List<string[]> Calls = [];
        public Task<string> Run(params string[] args)
        {
            Calls.Add(args);
            return Task.FromResult(args[0] switch
            {
                "help" => mode == "old" ? "unknown" : "PAC 2.17.1 connectivity",
                "env" => JsonSerializer.Serialize(new
                {
                    OrganizationId = mode == "org" ? "wrong" : settings.Dataverse.OrganizationId,
                    EnvironmentId = mode == "env" ? Guid.NewGuid().ToString() : settings.PowerPlatform.EnvironmentId,
                    UserName = mode == "identity" ? "unknown" : settings.PowerPlatform.PacIdentity
                }),
                "connectivity" => mode switch
                {
                    "text" => "not JSON",
                    "partial" => """{"value":[],"nextLink":"other"}""",
                    _ => """{"value":[{"name":"opaque","id":"/providers/Microsoft.PowerApps/apis/shared_commondataserviceforapps/connections/opaque","properties":{"displayName":"sample"}}]}"""
                },
                "connection" => args.Contains("help") ? "--environment --name --tenant-id --application-id --client-secret" : "done",
                _ => throw new InvalidOperationException()
            });
        }
    }

    [Theory]
    [InlineData("old")]
    [InlineData("env")]
    [InlineData("org")]
    [InlineData("identity")]
    [InlineData("text")]
    [InlineData("partial")]
    public async Task ValidateProfileAndResponse(string mode)
    {
        var runner = new Runner(cfg, mode);
        await Assert.ThrowsAsync<Block>(() => new PacProvider(cfg, runner).List());
        Assert.DoesNotContain(runner.Calls, x => x.Contains("create"));
    }

    [Fact]
    public async Task ExplicitEnvironmentAndJSON()
    {
        var runner = new Runner(cfg);
        var item = Assert.Single(await new PacProvider(cfg, runner).List());
        Assert.Equal("opaque", item.Id);
        Assert.Equal("RUNTIME_UNVERIFIED", item.Status);
        Assert.Equal(FlowTemplateEngine.Api, item.Connector);
        Assert.All(runner.Calls.Skip(1), args =>
        {
            Assert.Contains(cfg.PowerPlatform.EnvironmentId, args);
            Assert.Contains("--json", args);
        });
    }

    [Fact]
    public async Task SecretExposureDisabled()
    {
        await Assert.ThrowsAsync<Block>(() => new PacProvider(cfg, new Runner(cfg)).CheckCreation());
    }

    [Fact]
    public async Task ExplicitCreation()
    {
        var runner = new Runner(cfg);
        cfg.Execution.AllowPacSecretArgument = true;
        var variable = "ALLSETIC_RUNTIME_DUMMY";
        try
        {
            Environment.SetEnvironmentVariable(variable, "test-only");
            var connection = new ConnectionDefinition
            {
                Name = "DataverseMain",
                Connector = FlowTemplateEngine.Api,
                Authentication = "ServicePrincipal",
                DisplayName = "Name with spaces",
                Deployment = new() { CreateIfMissing = true }
            };
            await new PacProvider(cfg, runner).Create(connection, new()
            {
                Authentication = "ServicePrincipal",
                ClientId = Guid.NewGuid().ToString(),
                TenantId = Guid.NewGuid().ToString(),
                ClientSecretEnvironmentVariable = variable
            });
            var cmd = Assert.Single(runner.Calls, x => x.Contains("--client-secret"));
            Assert.Contains("Name with spaces", cmd);
            Assert.Contains(cfg.PowerPlatform.EnvironmentId, cmd);
        }
        finally { Environment.SetEnvironmentVariable(variable, null); }
    }

    [Fact]
    public async Task MissingExecutable()
    {
        await Assert.ThrowsAsync<Block>(() => new PacRunner(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()), default).Run("help"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"name":"x","id":"/apis/connector/connections/y"}""")]
    [InlineData("""{"name":"x","id":"/environments/other/apis/connector/connections/x"}""")]
    [InlineData("""{"name":"x","id":"/apis/connector/connections/x","properties":{"apiId":"wrong"}}""")]
    public void InvalidInventory(string input)
    {
        Assert.Throws<Block>(() => PacProvider.Decode(JsonNode.Parse(input)!, cfg.PowerPlatform.EnvironmentId));
    }
}
