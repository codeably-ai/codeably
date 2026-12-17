using System.Runtime.CompilerServices;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using AgentSmith.Contracts.Commands;
using AgentSmith.Tests.Pocs.Argo;
using AgentSmith.Tests.Pocs.Build;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Rollout;

/// <summary>2026-12-17-3524b: a follow reads at an Argo CD event of its Application when one comes before the poll; a
/// refused, ended or broken watch leaves the poll as it was.</summary>
public sealed class PocRolloutWatchTests
{
    private const int PollSeconds = 10;
    private static readonly ArgoApplicationState Healthy = new("Synced", "Healthy", null, "Succeeded", null);
    private static readonly ArgoApplicationState Progressing = new("Synced", "Progressing", null, "Running", null);

    private readonly FakeArgoCd _argo = new();
    private readonly TaskCompletionSource _go = new();

    [Fact]
    public async Task PocRolloutWatch_EventBeforePoll_ReadsAtOnce()
    {
        var clock = new WaitSignallingClock();
        Read(waiting: 1);
        _argo.Watch = token => Script(_go.Task, 1, null, token);

        var follow = Follow(clock);
        await clock.NextWaitAsync();
        var before = clock.GetUtcNow();
        _go.SetResult();

        var (reading, late) = await follow.OrHang("the follow to settle");
        reading.Kind.Should().Be(PocRolloutReadingKind.Settled);
        late.Should().BeFalse();
        clock.GetUtcNow().Should().Be(before);
        _argo.Polls.Should().Be(2);
    }

    [Fact]
    public async Task PocRolloutWatch_EventBurst_ReadsOnce()
    {
        var clock = new WaitSignallingClock();
        Read(waiting: 2);
        _argo.Watch = token => Script(_go.Task, 3, null, token);

        var follow = Follow(clock);
        await clock.NextWaitAsync();
        _go.SetResult();
        await clock.NextWaitAsync();
        _argo.Polls.Should().Be(2);
        clock.Advance(TimeSpan.FromSeconds(PollSeconds));

        (await follow.OrHang("the follow to settle")).Reading.Kind.Should().Be(PocRolloutReadingKind.Settled);
        _argo.Polls.Should().Be(3);
    }

    [Fact]
    public async Task PocRolloutWatch_WatchRefused_PollsAsBefore_AndStaysFollowed()
    {
        var clock = new SkippingClock();
        Read(waiting: 2);
        _argo.Watch = token => Script(Task.CompletedTask, 0, new ArgoCdException("refused", isRefusal: true), token);

        (await Follow(clock)).Reading.Kind.Should().Be(PocRolloutReadingKind.Settled);

        _argo.Polls.Should().Be(3);
        clock.Waits.Should().Be(2);
        _argo.Watches.Should().Be(1);
    }

    [Fact]
    public async Task PocRolloutWatch_WatchEndsMidway_PollsOn()
    {
        var clock = new SkippingClock();
        Read(waiting: 3);
        _argo.Watch = token => Script(Task.CompletedTask, 1, null, token, end: true);

        (await Follow(clock)).Reading.Kind.Should().Be(PocRolloutReadingKind.Settled);

        _argo.Polls.Should().Be(4);
        _argo.Watches.Should().BeGreaterThan(1);
    }

    [Fact]
    public async Task PocRolloutWatch_WatchTimesOut_ReopensAtNextPoll()
    {
        var clock = new SkippingClock();
        Read(waiting: 2);
        var opened = 0;
        _argo.Watch = token => ++opened == 1
            ? Script(Task.CompletedTask, 0, new ArgoCdException("timed out", isTransient: true), token)
            : Script(new TaskCompletionSource().Task, 0, null, token);

        (await Follow(clock)).Reading.Kind.Should().Be(PocRolloutReadingKind.Settled);

        _argo.Watches.Should().Be(2);
        clock.Waits.Should().Be(2);
    }

    [Fact]
    public async Task PocRolloutWatch_SettlesWhileWatchPending_ReturnsAndClosesStream()
    {
        Read(waiting: 0);

        (await Follow(new SkippingClock())).Reading.Kind.Should().Be(PocRolloutReadingKind.Settled);

        _argo.Watches.Should().Be(1);
        _argo.Closed.Should().Be(1);
    }

    private void Read(int waiting)
    {
        for (var i = 0; i < waiting; i++) _argo.Readings.Add((Progressing, PocRolloutVerdictTests.Live(image: PocRolloutVerdictTests.OldImage)));
        _argo.Readings.Add((Healthy, PocRolloutVerdictTests.Live()));
    }

    private Task<(PocRolloutReading Reading, bool Late)> Follow(TimeProvider clock)
    {
        var lines = new PocRolloutLines(Mock.Of<IEventPublisher>(), Mock.Of<IRunContextAccessor>(), NullLogger<PocRolloutLines>.Instance);
        var watch = new PocRolloutWatch(new PocRolloutVerdict(), lines, clock, NullLogger<PocRolloutWatch>.Instance);
        var budget = new PocRolloutBudget(clock.GetUtcNow().AddMinutes(10), "pocs.rollout.timeout_seconds");
        return watch.WatchAsync(new PipelineContext(), _argo, PocRolloutVerdictTests.Expected(), budget, PollSeconds, default);
    }

    private static async IAsyncEnumerable<ArgoApplicationState> Script(
        Task go, int events, Exception? failure, [EnumeratorCancellation] CancellationToken token, bool end = false)
    {
        await go.WaitAsync(token);
        for (var i = 0; i < events; i++) yield return Progressing;
        if (failure is not null) throw failure;
        if (end) yield break;
        await Task.Delay(Timeout.Infinite, token);
    }
}
