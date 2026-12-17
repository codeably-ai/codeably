using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Keeper;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Pocs;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Keeper;

/// <summary>2026-12-17-3524a: with warm_on_start the server takes one lease once it has started, so the kept sandbox is
/// held before the first PoC git operation; off (the default), it starts nothing.</summary>
public sealed class PocGitKeeperWarmupTests
{
    [Fact]
    public async Task Warmup_WarmOnStart_HoldsTheKeptSandbox()
    {
        var rig = new PocGitKeeperRig();

        await RunAsync(rig, warm: true);

        rig.Pods.Should().ContainSingle();
        (await rig.Register.TakeAsync(PocGitKeeper.HoldKey, default)).Should().BeSameAs(rig.Pods[0]);
    }

    [Fact]
    public async Task Warmup_Off_StartsNothing()
    {
        var rig = new PocGitKeeperRig();

        await RunAsync(rig, warm: false);

        rig.Pods.Should().BeEmpty();
    }

    [Fact]
    public async Task Warmup_SpawnFails_IsLoggedNotThrown()
    {
        var rig = new PocGitKeeperRig { Gate = new TaskCompletionSource() };
        rig.Gate.SetException(new InvalidOperationException("no capacity"));

        await FluentActions.Awaiting(() => RunAsync(rig, warm: true)).Should().NotThrowAsync();
    }

    private static async Task RunAsync(PocGitKeeperRig rig, bool warm)
    {
        var config = new AgentSmithConfig
        {
            Pocs = new PocsConfig { Enabled = true, GitSandbox = new PocGitSandboxConfig { WarmOnStart = warm } },
        };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        using var warmup = new PocGitKeeperWarmup(source, rig.Keeper, NullLogger<PocGitKeeperWarmup>.Instance);
        await warmup.StartAsync(default);
        await (warmup.ExecuteTask ?? Task.CompletedTask);
    }
}
