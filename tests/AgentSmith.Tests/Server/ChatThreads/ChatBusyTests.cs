using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>2026-12-08-c513a: the sign that a turn runs for a chat message, kept across replicas by thread.</summary>
public sealed class ChatBusyTests
{
    private static readonly ChatThread Thread = new("slack", "D1", "D1", "U1");

    private readonly RecordingThreadAdapter _slack = new("slack");
    private readonly RecordingThreadAdapter _teams = new("teams") { BusyRepeat = TimeSpan.FromMilliseconds(20) };
    private readonly InMemoryChatBusyMarks _marks = new();

    private ChatBusy Busy() => new(_marks, new ChatThreadAdapters([_slack, _teams], NullLogger<ChatThreadAdapters>.Instance),
        TimeProvider.System, NullLogger<ChatBusy>.Instance);

    [Fact]
    public async Task ChatBusy_Mark_ShowsTheSignAndRemembersTheMessage()
    {
        await Busy().MarkAsync(Thread, "1700.01", default);

        _slack.Busy.Should().Equal(("show", "1700.01"));
        _marks.Marks[ChatBusy.KeyOf(Thread)].Should().Equal("1700.01");
    }

    [Fact]
    public async Task ChatBusy_Clear_TakesTheSignOffEveryMessageThatWaited_OnAnyReplica()
    {
        await Busy().MarkAsync(Thread, "1700.01", default);
        await Busy().MarkAsync(Thread, "1700.02", default);

        await Busy().ClearAsync(Thread, default); // another instance, as another replica would be

        _slack.Busy.Where(b => b.Action == "clear").Select(b => b.MessageId).Should().BeEquivalentTo(["1700.01", "1700.02"]);
        _marks.Marks.Should().BeEmpty();
    }

    // An HttpClient timeout surfaces as a TaskCanceledException the caller's token did not raise.
    [Fact]
    public async Task ChatBusy_SlackTimesOutWhileShowing_TheTurnGoesOnAndTheMarkStays()
    {
        _slack.ShowThrows = new TaskCanceledException("the request timed out");

        await Busy().Invoking(b => b.MarkAsync(Thread, "1700.03", default)).Should().NotThrowAsync();

        _marks.Marks[ChatBusy.KeyOf(Thread)].Should().ContainSingle()
            .Which.Should().Be("1700.03", "the answer still takes off a sign that did arrive");
    }

    [Fact]
    public async Task ChatBusy_CallersCancellation_StillEndsTheTurn()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        _slack.ShowThrows = new OperationCanceledException(cancelled.Token);

        await Busy().Invoking(b => b.MarkAsync(Thread, "1700.04", cancelled.Token)).Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ChatBusy_Mark_IsKeptLongerThanAnyTurnRuns()
    {
        await Busy().MarkAsync(Thread, "1700.05", default);

        _marks.Lapse.Should().Be(ChatBusy.Kept);
        ChatBusy.Kept.Should().BeGreaterThan(ChatBusy.Fading, "a turn longer than the typing window still clears its hourglass");
    }

    [Fact]
    public async Task ChatBusy_FadingSign_OneLoopPerThread_EndsOnShutdown()
    {
        var thread = new ChatThread("teams", "19:d", "19:d", "A1");
        var busy = Busy();

        await busy.MarkAsync(thread, "act1", default);
        await busy.MarkAsync(thread, "act2", default);
        busy.Repeating.Should().Be(1);
        busy.Dispose();

        await TestWaits.UntilAsync(() => busy.Repeating == 0, "the repeat ended by the shutdown");
    }

    [Fact]
    public async Task ChatBusy_ClearWithoutMark_DoesNothing()
    {
        await Busy().ClearAsync(Thread, default);

        _slack.Busy.Should().BeEmpty();
    }

    [Fact]
    public async Task ChatBusy_MarksStoreDown_ShowsNothing_ANeverClearedSignIsWorseThanNone()
    {
        _marks.Fails = true;

        await Busy().MarkAsync(Thread, "1700.01", default);

        _slack.Busy.Should().BeEmpty();
    }

    [Fact]
    public async Task ChatBusy_FadingSign_IsShownAgainUntilCleared()
    {
        var thread = new ChatThread("teams", "19:c", "19:c", "A1");
        var busy = Busy();

        await busy.MarkAsync(thread, "act1", default);
        await TestWaits.UntilAsync(() => Shown() >= 3, "the sign shown again while the mark stands");
        await busy.ClearAsync(thread, default);
        var atClear = Shown();

        (await TestWaits.StaysAsync(() => Shown() <= atClear + 1)).Should()
            .BeTrue("a repeat already past its look may show once more, then it stops");
    }

    private int Shown()
    {
        lock (_teams.Busy) return _teams.Busy.Count(b => b.Action == "show");
    }
}
