using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>
/// The relational binding store and run-standing read: the two conditional writes that decide
/// which replica speaks, and what a run's row says about whether it has ended.
/// </summary>
public sealed class ChatRunBindingStoreTests : IDisposable
{
    private readonly ChatRunHarness _chat = new();

    public void Dispose() => _chat.Dispose();

    private IChatRunBindingStore Store => _chat.Get<IChatRunBindingStore>();

    [Fact]
    public void AddChatRunBinding_BindsTheRelationalStores()
    {
        Store.Should().BeOfType<DbChatRunBindingStore>();
        _chat.Get<IRunOutcomeReader>().Should().BeOfType<DbRunOutcomeReader>();
    }

    [Fact]
    public async Task TryRecordQuestion_TheSameQuestionTwice_IsWonOnce()
    {
        await Store.TryBindAsync(Fact("run-1", "t1"), default);

        (await Store.TryRecordQuestionAsync("run-1", "q1", "{}", default)).Should().BeTrue();
        (await Store.TryRecordQuestionAsync("run-1", "q1", "{}", default)).Should().BeFalse();
        (await Store.TryRecordQuestionAsync("run-1", "q2", "{}", default)).Should().BeTrue("a new question is new");
        (await Store.ListOpenAsync(default)).Single().QuestionId.Should().Be("q2");
    }

    [Fact]
    public async Task TryClose_IsWonOnce_AndAClosedBindingTakesNoQuestion()
    {
        await Store.TryBindAsync(Fact("run-1", "t1"), default);

        (await Store.TryCloseAsync("run-1", default)).Should().BeTrue();
        (await Store.TryCloseAsync("run-1", default)).Should().BeFalse();
        (await Store.TryRecordQuestionAsync("run-1", "q1", "{}", default)).Should().BeFalse();
        (await Store.ListOpenAsync(default)).Should().BeEmpty();
    }

    // 2026-12-06-d153e: a question posted as information is recorded once more when it gets its buttons, never twice.
    [Fact]
    public async Task TryRecordQuestion_InformationThenButtons_IsWonOnceEach()
    {
        await Store.TryBindAsync(Fact("run-1", "t1"), default);

        (await Store.TryRecordQuestionAsync("run-1", "q1", null, default)).Should().BeTrue();
        (await Store.TryRecordQuestionAsync("run-1", "q1", null, default)).Should().BeFalse();
        (await Store.TryRecordQuestionAsync("run-1", "q1", "{}", default)).Should().BeTrue("the buttons are new");
        (await Store.TryRecordQuestionAsync("run-1", "q1", "{}", default)).Should().BeFalse();
    }

    [Fact]
    public async Task TryBind_TheSameRunTwice_IsWonOnce()
    {
        (await Store.TryBindAsync(Fact("run-1", "t1"), default)).Should().BeTrue();
        (await Store.TryBindAsync(Fact("run-1", "t2"), default)).Should().BeFalse();
        (await Store.ListOpenAsync(default)).Should().ContainSingle().Which.ThreadId.Should().Be("t1");
    }

    [Fact]
    public async Task ListUnboundRuns_LeavesBoundRunsAndOtherTicketsOut()
    {
        _chat.SeedRunOn("run-1", "42", "running", finished: false);
        _chat.SeedRunOn("run-2", "42", "running", finished: false);
        _chat.SeedRunOn("run-3", "7", "running", finished: false);
        await Store.TryBindAsync(Fact("run-1", "t1"), default);

        (await Store.ListUnboundRunsAsync(["sample"], ["42"], default)).Select(r => r.RunId).Should().Equal("run-2");
    }

    [Fact]
    public async Task ReadOutcome_AWaitingRunHasNotEnded_AFinishedOneCarriesItsPullRequests()
    {
        _chat.SeedRun("run-w", "waiting_for_input", finished: false);
        _chat.SeedRun("run-s", "success", finished: true, "done", "https://x/pr/2", "https://x/pr/1");
        var reader = _chat.Get<IRunOutcomeReader>();

        (await reader.ReadAsync("run-w", default))!.IsEnded.Should().BeFalse();
        var success = (await reader.ReadAsync("run-s", default))!;
        success.IsEnded.Should().BeTrue();
        success.PullRequestUrls.Should().HaveCount(2);
        (await reader.ReadAsync("run-none", default)).Should().BeNull();
    }

    private static ChatRunBindingFact Fact(string runId, string? thread) =>
        new(runId, "slack", "C1", thread, "U1", null, DateTimeOffset.UtcNow);
}
