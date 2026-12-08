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
