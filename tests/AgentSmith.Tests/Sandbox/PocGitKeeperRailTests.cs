using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Server.Services.Sandbox;
using AgentSmith.Tests.TestSupport;
using Moq;
using StackExchange.Redis;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Sandbox;

/// <summary>
/// 2026-12-17-3524a: a kept PoC git sandbox has no live run and no held conversation, so the reapers spare it on its own
/// rail — its keeper's mark in the shared store, live while the keeper renews it, spared while the store cannot be read and
/// for one refresh period after the mark went missing (a flushed Redis), then a corpse.
/// </summary>
public sealed class PocGitKeeperRailTests
{
    private static readonly SandboxReapCandidate Keeper = new("pod-keeper", "job-k", "", "", TimeSpan.FromHours(1), IsPocGitKeeper: true);

    [Fact]
    public async Task SandboxReapJudge_KeeperMarkLive_Spares()
    {
        var marks = new Marks();
        await marks.MarkAsync("job-k", default);

        (await JudgeAsync(Reader(marks, new SettableClock()))).Should().Be(SandboxReapOutcome.KeeperIsMarked);
    }

    [Fact]
    public async Task SandboxReapJudge_KeeperMarkLapsed_IsOrphan()
    {
        var clock = new SettableClock();
        var reader = Reader(new Marks(), clock);
        await JudgeAsync(reader);

        clock.Now += IPocGitKeeperMarks.RefreshEvery;

        (await JudgeAsync(reader)).Should().Be(SandboxReapOutcome.Orphan, "a dead server renews no mark");
    }

    [Fact]
    public async Task SandboxReapJudge_KeeperMarkFlushed_SparedUntilRefreshLapses()
    {
        var clock = new SettableClock();
        var marks = new Marks();
        await marks.MarkAsync("job-k", default);
        var reader = Reader(marks, clock);
        (await JudgeAsync(reader)).Should().Be(SandboxReapOutcome.KeeperIsMarked);

        await marks.ClearAsync("job-k", default);
        (await JudgeAsync(reader)).Should().Be(SandboxReapOutcome.KeeperIsMarked, "a working keeper writes its mark back within a refresh");
        clock.Now += IPocGitKeeperMarks.RefreshEvery - TimeSpan.FromSeconds(1);
        (await JudgeAsync(reader)).Should().Be(SandboxReapOutcome.KeeperIsMarked);
        clock.Now += TimeSpan.FromSeconds(1);
        (await JudgeAsync(reader)).Should().Be(SandboxReapOutcome.Orphan);
    }

    [Fact]
    public async Task SandboxReapJudge_KeeperMarksUnreadable_Spares()
    {
        (await JudgeAsync(Reader(new Marks { Fails = true }, new SettableClock()))).Should().Be(SandboxReapOutcome.KeeperIsMarked);
    }

    [Fact]
    public async Task PocGitKeeperMarkReader_NoKeeperLabelled_ReadsNothing()
    {
        var marks = new Marks { Fails = true };

        var spared = await Reader(marks, new SettableClock()).ReadAsync([Keeper with { IsPocGitKeeper = false }], default);

        spared.Should().BeSameAs(SparedKeepers.None);
    }

    [Fact]
    public async Task RedisPocGitKeeperMarks_MarkThenClear_IsLiveThenNot()
    {
        var keys = new Dictionary<string, TimeSpan?>(StringComparer.Ordinal);
        var database = new Mock<IDatabase>();
        database.Setup(d => d.StringSetAsync(It.IsAny<RedisKey>(), It.IsAny<RedisValue>(), It.IsAny<TimeSpan?>(), It.IsAny<bool>(), It.IsAny<When>(), It.IsAny<CommandFlags>()))
            .Returns((RedisKey key, RedisValue _, TimeSpan? expiry, bool _, When _, CommandFlags _) => { keys[key.ToString()] = expiry; return Task.FromResult(true); });
        database.Setup(d => d.KeyExistsAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .Returns((RedisKey key, CommandFlags _) => Task.FromResult(keys.ContainsKey(key.ToString())));
        database.Setup(d => d.KeyDeleteAsync(It.IsAny<RedisKey>(), It.IsAny<CommandFlags>()))
            .Returns((RedisKey key, CommandFlags _) => Task.FromResult(keys.Remove(key.ToString())));
        var marks = new RedisPocGitKeeperMarks(Mock.Of<IConnectionMultiplexer>(m => m.GetDatabase(It.IsAny<int>(), It.IsAny<object?>()) == database.Object));

        await marks.MarkAsync("job-k", default);
        (await marks.LiveAsync(["job-k", "job-x"], default)).Should().BeEquivalentTo(["job-k"]);
        keys[RedisPocGitKeeperMarks.KeyOf("job-k")].Should().Be(IPocGitKeeperMarks.Lifetime, "a dead server's mark lapses");
        await marks.ClearAsync("job-k", default);
        (await marks.LiveAsync(["job-k"], default)).Should().BeEmpty();
    }

    [Fact]
    public void Labels_AKeeperSpec_IsLabelledOnPodAndContainer_AndReadBack()
    {
        var keeper = new SandboxSpec("git:1", ResourceLimits.Default, "agent:1") { PocGitKeeper = true, Env = new Dictionary<string, string> { ["A"] = "1" } };
        var pod = new PodSpecBuilder(new SandboxPodLabels(new SandboxOwnerIdentity("store")), new PodSecurity(new KubernetesSandboxOptions()))
            .Build("pod-keeper", "job-k", "redis:6379", keeper, owner: null);
        pod.Metadata.CreationTimestamp = DateTime.UtcNow;
        var container = new DockerContainerSpecBuilder(new SandboxOwnerIdentity("store"), new DockerHardening(new DockerSandboxOptions()))
            .BuildToolchain("c", new DockerSandboxVolumeSet("shared", "work", null), "job-k", "redis:6379",
                keeper);

        SandboxPodCandidates.From([pod], DateTimeOffset.UtcNow).Single().IsPocGitKeeper.Should().BeTrue();
        container.Labels[DockerContainerSpecBuilder.PocGitKeeperLabel].Should().Be("true");
        pod.Spec.Containers[0].Env.Should().Contain(e => e.Name == "A" && e.Value == "1");
        container.Env.Should().Contain("A=1");
        new SandboxPodLabels(new SandboxOwnerIdentity("store")).Build("job-1", "run-1")
            .Should().NotContainKey(SandboxPodLabels.PocGitKeeperLabel, "every other sandbox carries no keeper label");
    }

    private static async Task<SandboxReapOutcome> JudgeAsync(PocGitKeeperMarkReader reader)
    {
        var spared = await reader.ReadAsync([Keeper], default);
        return SandboxReapJudge.Judge([Keeper], new HashSet<string>(), HeldConversations.None, TimeSpan.FromMinutes(1), spared).Single().Outcome;
    }

    private static PocGitKeeperMarkReader Reader(IPocGitKeeperMarks marks, TimeProvider clock) =>
        new(marks, clock, NullLogger<PocGitKeeperMarkReader>.Instance);

    private sealed class Marks : IPocGitKeeperMarks
    {
        private readonly HashSet<string> _live = new(StringComparer.Ordinal);

        public bool Fails { get; init; }

        public Task MarkAsync(string jobId, CancellationToken cancellationToken) { _live.Add(jobId); return Task.CompletedTask; }

        public Task ClearAsync(string jobId, CancellationToken cancellationToken) { _live.Remove(jobId); return Task.CompletedTask; }

        public Task<IReadOnlySet<string>> LiveAsync(IReadOnlyCollection<string> jobIds, CancellationToken cancellationToken) =>
            Fails ? throw new InvalidOperationException("redis down")
                : Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(jobIds.Where(_live.Contains), StringComparer.Ordinal));
    }
}
