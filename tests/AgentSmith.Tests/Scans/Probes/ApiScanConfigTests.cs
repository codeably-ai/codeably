using AgentSmith.Application.Services.Configuration;
using AgentSmith.Application.Services.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Core.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Scans.Probes;

/// <summary>2026-12-10-0e50c: api_scan binds from codeably.yml with 200 requests, 4000 characters and 30 seconds by
/// default, and a value its rule refuses is refused at load naming the key.</summary>
public sealed class ApiScanConfigTests : IDisposable
{
    private readonly string _tempFile = Path.Combine(Path.GetTempPath(), $"agentsmith-api-scan-{Guid.NewGuid():N}.yml");

    public void Dispose()
    {
        if (File.Exists(_tempFile)) File.Delete(_tempFile);
    }

    private AgentSmithConfig Load(string yaml)
    {
        File.WriteAllText(_tempFile, yaml);
        return new YamlConfigurationLoader(new RawConfigMaterializer(new ProjectConfigNormalizer(), new EffectiveTriggerBuilder(),
            new DeploymentDefaultsApplier(), new ConfigCatalogResolver(), new AgentSmithPaths()), new NoOpSystemEventPublisher())
            .LoadConfig(_tempFile);
    }

    [Fact]
    public void ApiScan_Default_IsBoundedAndValid()
    {
        var config = Load("projects: {}\n");

        config.ApiScan.MaxProbeRequests.Should().Be(200);
        config.ApiScan.ProbeBodyChars.Should().Be(4000);
        config.ApiScan.ProbeTimeoutSeconds.Should().Be(30);
        ApiScanConfigValidator.Findings(config).Should().BeEmpty();
    }

    [Fact]
    public void ApiScan_BindsFromYaml_AndARefusedValueNamesItsKey()
    {
        var config = Load("projects: {}\napi_scan:\n  max_probe_requests: 50\n  probe_timeout_seconds: 0\n");

        config.ApiScan.MaxProbeRequests.Should().Be(50);
        ApiScanConfigValidator.Findings(config).Should().ContainSingle()
            .Which.Reason.Should().Contain("api_scan.probe_timeout_seconds is 0");
    }
}
