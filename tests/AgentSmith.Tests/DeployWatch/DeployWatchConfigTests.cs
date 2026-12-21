using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using AgentSmith.Infrastructure.Core.Services.Configuration.Studio;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Deployment;
using FluentAssertions;

namespace AgentSmith.Tests.DeployWatch;

/// <summary>2026-12-20-7534i: deploy_watch on a project — off (window 0) by default; a negative key is refused by name, in the
/// file and in the studio; the run's seeds are strings; a series member's base is its id less the letter.</summary>
public sealed class DeployWatchConfigTests
{
    private const string Yaml = """
        agents:
          a: { provider: anthropic, model: m }
        trackers:
          t: { type: jira, url: https://t.test, project: P, auth: s, email: a@t.test }
        secrets: { s: x }
        repos:
          target: { url: https://git.test/target, auth: s }
        projects:
          app:
            agent: a
            tracker: t
            repos: [target]
            pipeline: code
        """;

    [Fact]
    public void LoadConfig_NoBlock_IsOff_ABlockIsRead()
    {
        Load(Yaml).Config.Projects["app"].DeployWatch.WindowMinutes.Should().Be(0);
        var watch = Load(Yaml + "\n    deploy_watch: { window_minutes: 30, rollout_lag_minutes: 5 }\n").Config.Projects["app"].DeployWatch;
        (watch.WindowMinutes, watch.RolloutLagMinutes).Should().Be((30, 5));
    }

    [Fact]
    public void LoadConfig_NegativeWindow_IsAFindingNamingTheKey()
    {
        var (config, findings) = Load(Yaml + "\n    deploy_watch: { window_minutes: -1 }\n");

        config.Projects.Should().NotContainKey("app");
        findings.Should().ContainSingle(f => f.Reason.Contains(DeployWatchConfig.WindowKey + " is -1"));
    }

    [Fact]
    public void Studio_PatchAndProjection_RoundTripTheBlock_AndRefuseANegativeLag()
    {
        var patched = RawProjectPatch.Apply(new ProjectEntity("app", "a", "t", [], null, [], DeployWatch: new ProjectDeployWatch(30)), new RawProjectEntry());

        (patched.DeployWatch!.WindowMinutes, patched.DeployWatch.RolloutLagMinutes).Should().Be((30, 0));
        ProjectEntityMapping.ToProject("app", patched).DeployWatch.Should().Be(new ProjectDeployWatch(30, 0));
        var refused = () => RawProjectPatch.Apply(new ProjectEntity("app", "a", "t", [], null, [], DeployWatch: new ProjectDeployWatch(30, -2)), new RawProjectEntry());
        refused.Should().Throw<ConfigurationException>().WithMessage($"*{DeployWatchConfig.RolloutLagKey} is -2*");
    }

    [Fact]
    public void Seeds_AreStrings_AndNameTheContextRepository()
    {
        var record = DeployWatchStore.Green("d-1");
        var seeds = DeployWatchLauncher.Seeds(new DeployWatchLaunch(record, "w-1", "v1", DeployWatchStore.Settled, 30), "app");

        seeds.Values.Should().AllBeOfType<string>("the request survives the queue");
        seeds.Should().ContainKey(AgentSmith.Contracts.Commands.ContextKeys.SourceOverrideRepo).WhoseValue.Should().Be("app");
    }

    [Theory]
    [InlineData("2026-12-20-7534a", "2026-12-20-7534")]
    [InlineData("2026-12-20-7534", "2026-12-20-7534")]
    [InlineData("p0057a", "p0057")]
    [InlineData("p0057", "p0057")]
    public void SeriesBaseOf_DropsOnlyASeriesLetter(string spec, string series) =>
        DeployWatchRepository.SeriesBaseOf(spec).Should().Be(series);

    private static (AgentSmithConfig Config, IReadOnlyList<StartupFinding> Findings) Load(string yaml)
    {
        var resolver = new ConfigCatalogResolver();
        var config = resolver.Resolve(new RawConfigYaml().Deserialize(yaml));
        return (config, resolver.LastFindings);
    }
}
