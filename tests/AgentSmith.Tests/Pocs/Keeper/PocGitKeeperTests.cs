using AgentSmith.Application.Services.Pocs.Keeper;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Keeper;

/// <summary>
/// 2026-12-17-3524a: one kept PoC git sandbox per server. A lease takes it from the register or spawns it, concurrent leases
/// share it, the last one holds it back; an eviction or a dead agent makes the next lease spawn anew; idle past the keep
/// it is removed without the grace. The pod is spawned from the defaults, labelled a keeper, its agent told the keep.
/// </summary>
public sealed class PocGitKeeperTests
{
    private static readonly TimeSpan Keep = TimeSpan.FromHours(2);

    [Fact]
    public async Task PocGitKeeper_SecondLease_ReusesThePod()
    {
        var rig = new PocGitKeeperRig();

        await using (await rig.Keeper.LeaseAsync(Keep, default)) { }
        await using (await rig.Keeper.LeaseAsync(Keep, default)) { }

        rig.Pods.Should().ContainSingle("the second operation runs in the pod the first one held back");
        rig.Pods[0].ForceRemoved.Should().BeFalse();
        rig.Pods[0].Disposed.Should().BeFalse("a kept pod is never disposed with the grace");
    }

    [Fact]
    public async Task PocGitKeeper_ConcurrentLeases_ShareThePod()
    {
        var rig = new PocGitKeeperRig();

        var first = await rig.Keeper.LeaseAsync(Keep, default);
        var second = await rig.Keeper.LeaseAsync(Keep, default);

        rig.Pods.Should().ContainSingle();
        first.Backend().Should().BeSameAs(second.Backend());
        first.WorkDirectory().Should().NotBe(second.WorkDirectory(), "each operation works in a folder of its own");
        await first.DisposeAsync();
        (await rig.Register.TakeAsync(PocGitKeeper.HoldKey, default)).Should().BeNull("a pod in use is never held, so no eviction can take it");
        await second.DisposeAsync();
        (await rig.Register.TakeAsync(PocGitKeeper.HoldKey, default)).Should().BeSameAs(rig.Pods[0], "the last lease holds it back");
    }

    [Fact]
    public async Task PocGitKeeper_ConcurrentFirstLeases_CreateOnePod()
    {
        var rig = new PocGitKeeperRig { Gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously) };

        var first = rig.Keeper.LeaseAsync(Keep, default);
        var second = rig.Keeper.LeaseAsync(Keep, default);
        rig.Gate.SetResult();
        await using var a = await first;
        await using var b = await second;

        rig.Pods.Should().ContainSingle("take-or-create runs behind one gate");
    }

    [Fact]
    public async Task PocGitKeeper_EvictedWhileIdle_CreatesANewPod()
    {
        var rig = new PocGitKeeperRig();
        await using (await rig.Keeper.LeaseAsync(Keep, default)) { }

        (await rig.Register.EvictAsync(default)).Should().Be(1);
        await using (await rig.Keeper.LeaseAsync(Keep, default)) { }

        rig.Pods.Should().HaveCount(2);
        rig.Pods[0].ForceRemoved.Should().BeTrue("run admission evicts the idle kept pod");
    }

    [Fact]
    public async Task PocGitKeeper_DeadHeartbeat_CreatesANewPod()
    {
        var rig = new PocGitKeeperRig();
        await using (await rig.Keeper.LeaseAsync(Keep, default)) { }

        rig.Alive = false;
        await using (await rig.Keeper.LeaseAsync(Keep, default)) { }

        rig.Pods.Should().HaveCount(2);
        rig.Pods[0].ForceRemoved.Should().BeTrue("the register removes a held pod whose agent is gone");
    }

    [Fact]
    public async Task PocGitKeeper_IdlePastKeepSeconds_ForceRemoves()
    {
        var rig = new PocGitKeeperRig();

        await using (await rig.Keeper.LeaseAsync(TimeSpan.FromMilliseconds(50), default)) { }

        (await TestWaits.ReachedAsync(() => rig.Pods[0].ForceRemoved)).Should().BeTrue("the keep has lapsed");
        rig.Pods[0].Disposed.Should().BeFalse("the idle removal skips the shutdown grace");
        (await rig.Register.TakeAsync(PocGitKeeper.HoldKey, default)).Should().BeNull();
    }

    [Fact]
    public async Task PocGitKeeper_Spawn_IsAKeeperFromTheDefaults_ThatWaitsOutTheKeep()
    {
        var rig = new PocGitKeeperRig();

        await using (await rig.Keeper.LeaseAsync(TimeSpan.FromSeconds(7200), default)) { }

        var spec = rig.Specs.Should().ContainSingle().Subject;
        spec.PocGitKeeper.Should().BeTrue();
        spec.RunId.Should().BeNull("one pod serves every run and person");
        spec.ConversationId.Should().BeNull();
        spec.Secrets.Should().Be(ResolvedSandboxSecrets.Empty);
        spec.NoPackageCaches.Should().BeTrue();
        spec.Env.Should().Contain(PocGitKeeperPods.IdleCyclesVariable, "121", "ceil(7200 / 60) + 1 idle minutes");
    }

    [Fact]
    public async Task PocGitKeeper_DisposeAsync_RemovesTheHeldPod()
    {
        var rig = new PocGitKeeperRig();
        await using (await rig.Keeper.LeaseAsync(Keep, default)) { }

        await rig.Keeper.DisposeAsync();

        rig.Pods[0].ForceRemoved.Should().BeTrue("the host stops");
    }
}
