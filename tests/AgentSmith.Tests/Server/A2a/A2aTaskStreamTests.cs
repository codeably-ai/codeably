using System.Net;
using System.Text.Json.Nodes;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Tests.Server.Mcp.Talk;
using FluentAssertions;
using static AgentSmith.Tests.Server.A2a.A2aStreamFrames;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: the events after a send's first Task, over a scripted sequence of views — one WORKING update per
/// milestone line and none twice, the count of those a read could not list, the settled INPUT_REQUIRED for a reply, a
/// question and a draft, CANCELED for a page that leads or a conversation gone, the idle close, and a failed read.
/// </summary>
public sealed class A2aTaskStreamTests
{
    private readonly A2aRig _rig = new();

    // Where a message sent into the opened conversation lands: after its two turns, with no question.
    private static readonly TalkMark Sent = new(2, null, true);

    [Fact]
    public async Task Milestones_OnePerLineNoneRepeated_AndTheCountWhenMoreThanListed()
    {
        var routes = Turn();
        routes.OnRead = r => Script(r, r.Reads switch
        {
            1 => () => r.Steps.Add(("tool", "Planner › write_spec", "spec.md", 1)),
            3 => () => r.Steps.AddRange(Enumerable.Range(2, 7).Select(i => ("tool", "Planner › edit_spec", (string?)$"part {i}", i))),
            4 => () => { r.Computing = false; r.Transcript.Add(("assistant", "Drafted.")); },
            _ => null,
        });

        var said = await FollowAsync();

        said.Should().Equal("WORKING: Planner started", "WORKING: Draft file written: spec.md",
            "WORKING: 2 earlier milestones not listed", "WORKING: Draft file edited: part 4", "WORKING: Draft file edited: part 5",
            "WORKING: Draft file edited: part 6", "WORKING: Draft file edited: part 7", "WORKING: Draft file edited: part 8",
            "INPUT_REQUIRED: Drafted.");
    }

    [Theory]
    [InlineData("reply", "INPUT_REQUIRED: Dark mode on every screen?")]
    [InlineData("question", "INPUT_REQUIRED: Which theme?")]
    [InlineData("draft", "INPUT_REQUIRED: Here is a draft.")]
    public async Task Settled_ARepliesAQuestionOrADraft_IsInputRequiredThenTheStreamEnds(string kind, string expected)
    {
        var routes = Turn();
        routes.OnRead = r => Script(r, r.Reads == 2 ? () => Answer(r, kind) : null);

        var said = await FollowAsync();

        said.Should().Equal(expected);
        routes.Reads.Should().Be(2, "the stream closes once the turn settled");
    }

    [Theory]
    [InlineData(true, "CANCELED: A person took this conversation over")]
    [InlineData(false, "CANCELED: Conversation d-1 is not open any more")]
    public async Task Canceled_ThePageLeadsOrTheConversationIsGone(bool pageLeads, string expected)
    {
        Turn().OnRead = r => Script(r, r.Reads == 2 ? () => { if (pageLeads) r.LedBy = "person"; else r.Open = false; } : null);

        (await FollowAsync()).Single().Should().StartWith(expected);
    }

    [Fact]
    public async Task Idle_NoChangeForTheWait_SaysToResubscribeAndCloses()
    {
        Turn();

        var said = await FollowAsync(waitSeconds: 3);

        said.Single().Should().StartWith("WORKING: No change for 3 seconds (dialogue.a2a_wait_seconds)").And.Contain("SubscribeToTask");
    }

    [Fact]
    public async Task AFailedRead_IsAnErrorEventThenTheEnd()
    {
        Turn().OnRead = r => Script(r, r.Reads == 3 ? () => r.ReadStatus = HttpStatusCode.Forbidden : null);

        (await FollowAsync()).Should().Equal("error -32001");
    }

    [Fact]
    public async Task TheRequestAborted_EndsTheStream()
    {
        Turn();
        using var aborted = new CancellationTokenSource();
        _rig.Clock.OnPoll = poll => { if (poll == 2) aborted.Cancel(); };

        var follow = () => FollowAsync(ct: aborted.Token);

        await follow.Should().ThrowAsync<OperationCanceledException>();
    }

    private FakeDialogRoutes Turn()
    {
        var routes = _rig.Opened("d-1");
        routes.Transcript.Add(("user", "And the footer?"));
        routes.Computing = true;
        return routes;
    }

    private static void Script(FakeDialogRoutes routes, Action? change) => change?.Invoke();

    private static void Answer(FakeDialogRoutes r, string kind)
    {
        r.Computing = false;
        if (kind == "question") r.Question = new JsonObject { ["questionId"] = "q1", ["kind"] = "freetext", ["text"] = "Which theme?" };
        else r.Transcript.Add(("assistant", kind == "draft" ? "Here is a draft." : "Dark mode on every screen?"));
        if (kind != "draft") return;
        r.Question = new JsonObject { ["questionId"] = "p-7", ["kind"] = "approval", ["text"] = "Approve?" };
        r.ProposalQuestions = [];
    }

    private async Task<List<string>> FollowAsync(int waitSeconds = 30, CancellationToken ct = default)
    {
        var said = new List<string>();
        await foreach (var item in _rig.Stream(_rig.TalkRoutes()).FollowAsync("d-1", "Bearer agent", Sent, false, waitSeconds, ct))
            said.Add(Said(item));
        return said;
    }
}
