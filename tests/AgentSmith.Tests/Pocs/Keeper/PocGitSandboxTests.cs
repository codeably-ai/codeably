using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.Keeper;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Pocs.Keeper;

/// <summary>
/// 2026-12-17-3524a: PoC git work leases the kept sandbox unless keep_seconds is 0 or the project sets sandbox settings of
/// its own; then it opens a fresh sandbox of the project's, stamped with the run and removed without the grace.
/// </summary>
public sealed class PocGitSandboxTests
{
    [Fact]
    public async Task PocGitSandbox_KeepSecondsZero_OpensAFreshSandbox()
    {
        var rig = new PocGitKeeperRig();

        await using (await Sandboxes(rig, keepSeconds: 0).OpenAsync(new ResolvedProject { Name = "poc-target-main" }, default)) { }

        var spec = rig.Specs.Should().ContainSingle().Subject;
        spec.PocGitKeeper.Should().BeFalse();
        spec.RunId.Should().Be("run-1");
        rig.Pods[0].ForceRemoved.Should().BeTrue("a fresh git sandbox goes without the ten-second grace");
        rig.Pods[0].Disposed.Should().BeFalse();
    }

    [Fact]
    public async Task PocGitSandbox_ProjectWithOwnSandboxSettings_OpensAFreshSandbox()
    {
        var rig = new PocGitKeeperRig();
        var project = new ResolvedProject { Name = "poc-ann", Sandbox = new SandboxConfig { ToolchainImage = "custom/git:1" } };

        await using (await Sandboxes(rig, keepSeconds: 7200).OpenAsync(project, default)) { }

        var spec = rig.Specs.Should().ContainSingle().Subject;
        spec.ToolchainImage.Should().Be("custom/git:1", "the project's own settings still apply");
        spec.PocGitKeeper.Should().BeFalse();
        rig.Pods[0].ForceRemoved.Should().BeTrue();
    }

    [Fact]
    public async Task PocGitSandbox_ProjectWithoutOwnSettings_LeasesTheKeptSandbox()
    {
        var rig = new PocGitKeeperRig();
        var sandboxes = Sandboxes(rig, keepSeconds: 7200);

        await using (await sandboxes.OpenAsync(new ResolvedProject { Name = "poc-ann" }, default)) { }
        await using (await sandboxes.OpenAsync(new ResolvedProject { Name = "poc-bob" }, default)) { }

        rig.Specs.Should().ContainSingle().Which.PocGitKeeper.Should().BeTrue();
        rig.Pods[0].ForceRemoved.Should().BeFalse();
    }

    private static PocGitSandbox Sandboxes(PocGitKeeperRig rig, int keepSeconds)
    {
        var config = new AgentSmithConfig { Pocs = new PocsConfig { GitSandbox = new PocGitSandboxConfig { KeepSeconds = keepSeconds } } };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        return new PocGitSandbox(rig.Factory, PocGitKeeperRig.SpecBuilder(), Mock.Of<IRunContextAccessor>(r => r.CurrentRunId == "run-1"),
            rig.Keeper, source);
    }
}
