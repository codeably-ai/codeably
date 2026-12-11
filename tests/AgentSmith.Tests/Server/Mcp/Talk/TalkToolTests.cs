using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: talk over the faked spec-dialog routes — it opens on a project, continues by the id, speaks as the
/// agent surface, answers only the reply text, the id and an offered draft's proposal id, says a turn past the wait still
/// runs naming the key, and decides a draft through the message route the card's button posts to.
/// </summary>
public sealed class TalkToolTests
{
    private readonly TalkRig _rig = new();

    [Fact]
    public async Task Talk_AFirstCall_OpensOnTheProjectAsTheAgentSurface()
    {
        Replies("Which screens does it touch?");

        var (text, isError) = await _rig.TalkAsync(new { message = "Add a dark mode", project = "alpha" });

        isError.Should().BeFalse(text);
        var post = _rig.Routes.Posts.Single();
        post["text"]!.GetValue<string>().Should().Be("Add a dark mode");
        post["project"]!.GetValue<string>().Should().Be("alpha");
        post["dialogId"]!.GetValue<string>().Should().MatchRegex("^d-[0-9a-f]{16}$");
        _rig.Routes.Nonces.Single().Should().Be(_rig.Nonce.Value, "the turn it starts is an agent's");
        text.Should().Be($"Which screens does it touch?\n\nconversation: {post["dialogId"]}");
    }

    [Fact]
    public async Task Talk_ALaterCall_ContinuesByTheId()
    {
        Opened();
        Replies("Got it.");

        var (text, _) = await _rig.TalkAsync(new { message = "Settings only", conversation = "d-1" });

        var post = _rig.Routes.Posts.Single();
        post["dialogId"]!.GetValue<string>().Should().Be("d-1");
        post.ContainsKey("project").Should().BeFalse();
        text.Should().Be("Got it.\n\nconversation: d-1", "the earlier reply is not answered again");
    }

    [Fact]
    public async Task Talk_PastTheWait_AnswersStillRunningNamingTheValueAndTheKey()
    {
        _rig.WaitSeconds = 1;
        _rig.Routes.OnPost = (routes, _) => routes.Computing = true;

        var (text, isError) = await _rig.TalkAsync(new { message = "Add a dark mode", project = "alpha" });

        isError.Should().BeFalse();
        text.Should().StartWith("No reply yet: the turn is still running. talk waited 1 seconds (dialogue.mcp_talk_wait_seconds)")
            .And.Contain("Call talk again with conversation \"d-").And.Contain("alone, no message");
    }

    [Fact]
    public async Task Talk_AnOfferedDraft_AnswersOnlyTheReplyTheIdAndTheProposal()
    {
        Opened();
        _rig.Routes.OnPost = (routes, _) =>
        {
            routes.Transcript.Add(("assistant", "Here is a spec for dark mode."));
            routes.Question = new JsonObject { ["questionId"] = "p-7", ["kind"] = "approval", ["text"] = "Approve?" };
            routes.ProposalQuestions = [new JsonObject { ["question"] = "Which tracker?", ["proposal"] = "Jira" }];
        };

        var (text, _) = await _rig.TalkAsync(new { message = "Write it up", conversation = "d-1" });

        text.Should().Be("Here is a spec for dark mode.\n\nconversation: d-1"
            + "\nproposal: p-7 (decide approves it, which files it, or rejects it)\nopen questions:\n- Which tracker?");
        text.Should().NotContain("beta", "no project list, no page state");
    }

    [Fact]
    public async Task Talk_Decide_ApprovesThroughTheProposalRoute()
    {
        Opened();
        Replies("Filed ALPHA-12.");

        var (text, _) = await _rig.TalkAsync(new { conversation = "d-1", decide = new { proposal_id = "p-7", decision = "approve" } });

        _rig.Routes.Paths.Should().Contain("POST /api/spec-dialog/messages");
        var post = _rig.Routes.Posts.Single();
        (post["text"]!.GetValue<string>(), post["proposalId"]!.GetValue<string>()).Should().Be(("approve", "p-7"));
        _rig.Routes.Nonces.Single().Should().Be(_rig.Nonce.Value);
        text.Should().Be("Filed ALPHA-12.\n\nconversation: d-1");
    }

    [Fact]
    public async Task Talk_TheConversationAlone_CollectsTheReplyOfTheRunningTurn()
    {
        Opened();
        _rig.Routes.Transcript.Add(("user", "Add a dark mode"));
        _rig.Routes.Computing = true;
        _rig.Routes.OnRead = routes =>
        {
            if (routes.Reads < 2) return;
            routes.Computing = false;
            if (routes.Transcript[^1].Role == "user") routes.Transcript.Add(("assistant", "Done thinking."));
        };

        var (text, _) = await _rig.TalkAsync(new { conversation = "d-1" });

        _rig.Routes.Posts.Should().BeEmpty("a call with the id alone says nothing");
        text.Should().Be("Done thinking.\n\nconversation: d-1");
    }

    [Fact]
    public async Task Talk_ATurnBlockedOnItsQuestion_AnswersTheQuestion()
    {
        Opened();
        _rig.Routes.OnPost = (routes, _) =>
            routes.Question = new JsonObject { ["questionId"] = "q1", ["kind"] = "freetext", ["text"] = "Which theme?" };

        var (text, _) = await _rig.TalkAsync(new { message = "Go", conversation = "d-1" });

        text.Should().Be("codeably asks: Which theme?\n\nconversation: d-1");
    }

    [Fact]
    public async Task Talk_AnsweringTheTurnsQuestion_IsNotAnsweredWithThatQuestionAgain()
    {
        Opened();
        _rig.Routes.StoresLate = true;
        _rig.Routes.Question = new JsonObject { ["questionId"] = "q1", ["kind"] = "freetext", ["text"] = "Which theme?" };
        _rig.Routes.OnPost = (routes, _) =>
        {
            routes.Question = null;
            routes.Transcript.Add(("assistant", "Dark it is."));
        };

        var (text, _) = await _rig.TalkAsync(new { message = "Dark", conversation = "d-1" });

        text.Should().Be("Dark it is.\n\nconversation: d-1", "the question the message answers is still shown until the dispatch takes it");
    }

    [Fact]
    public async Task Talk_TheIdAloneOnAReplicaThatSeesNoTurn_WaitsForTheReply()
    {
        Opened();
        _rig.Routes.Transcript.Add(("user", "Add a dark mode"));
        _rig.Routes.OnRead = routes =>
        {
            if (routes.Reads == 3) routes.Transcript.Add(("assistant", "Done thinking."));
        };

        var (text, _) = await _rig.TalkAsync(new { conversation = "d-1" });

        text.Should().Be("Done thinking.\n\nconversation: d-1", "no turn computing here does not mean the turn ended");
    }

    [Fact]
    public async Task Talk_AFailedReadAfterTheMessageWasAccepted_IsNotAnError()
    {
        Opened();
        _rig.Routes.OnPost = (routes, _) => routes.ReadStatus = HttpStatusCode.BadGateway;

        var (text, isError) = await _rig.TalkAsync(new { message = "hi", conversation = "d-1" });

        isError.Should().BeFalse("the message was sent; an error would have the caller send it again");
        text.Should().StartWith("No reply yet");
    }

    [Fact]
    public async Task Talk_TheProject_ComparesAsAConfigurationName()
    {
        Replies("Hello.");

        await _rig.TalkAsync(new { message = "hi", project = "ALPHA" });

        _rig.Routes.Posts.Single()["project"]!.GetValue<string>().Should().Be("alpha");
    }

    [Theory]
    [InlineData("{\"message\":\"hi\"}", "A first talk names a project and a message")]
    [InlineData("{\"message\":\"hi\",\"project\":\"alpha\",\"run_id\":\"r\"}", "talk takes no run_id")]
    [InlineData("{\"conversation\":\"d-1\",\"message\":\"hi\",\"decide\":{\"proposal_id\":\"p\",\"decision\":\"approve\"}}", "not both")]
    [InlineData("{\"conversation\":\"d-1\",\"decide\":{\"proposal_id\":\"p\",\"decision\":\"maybe\"}}", "decide takes")]
    [InlineData("{\"conversation\":\"d-1\",\"project\":\"alpha\",\"message\":\"hi\"}", "project opens a conversation")]
    public async Task Talk_AWrongShape_IsAnErrorNamingWhatItTakes(string arguments, string reason)
    {
        var (text, isError) = await _rig.TalkAsync(JsonNode.Parse(arguments)!);

        isError.Should().BeTrue();
        text.Should().Contain(reason);
        _rig.Routes.Posts.Should().BeEmpty();
    }

    [Fact]
    public async Task Talk_AProjectTheCallerMayNotOpen_IsAnError()
    {
        var (text, isError) = await _rig.TalkAsync(new { message = "hi", project = "gamma" });

        isError.Should().BeTrue();
        text.Should().Be("There is no project gamma you may open a conversation in; you may in: alpha, beta.");
    }

    [Fact]
    public async Task Talk_AConversationThatIsNotOpen_IsAnError()
    {
        var (text, isError) = await _rig.TalkAsync(new { message = "hi", conversation = "d-gone" });

        isError.Should().BeTrue();
        text.Should().Be("There is no open conversation d-gone; open one with a project and a message.");
    }

    [Fact]
    public async Task Talk_ARefusedMessage_IsTheRoutesError()
    {
        Opened();
        _rig.Routes.PostStatus = HttpStatusCode.Forbidden;

        var (text, isError) = await _rig.TalkAsync(new { message = "hi", conversation = "d-1" });

        isError.Should().BeTrue();
        text.Should().Be("The route answered 403: refused");
    }

    // 2026-12-07-b471b: one test per outcome class. A turn that failed, hit its cost cap or was cancelled leaves its line
    // in the transcript, and talk answered it already (recorded here); a refusal pushed alone left talk waiting, kept now.
    [Fact]
    public async Task Talk_RefusedBeforeStart_WhileAnotherTurnComputes_AnswersTheKeptRefusalAtOnce()
    {
        Opened();
        _rig.Routes.Computing = true;
        _rig.Routes.OnPost = (routes, _) => routes.Notice(InProgress);

        var (text, isError) = await _rig.TalkAsync(new { message = "and the export too", conversation = "d-1" });

        isError.Should().BeFalse();
        text.Should().Be($"{InProgress}\n\nconversation: d-1", "the steward's turn still computes, yet nothing runs for this message");
    }

    [Fact]
    public async Task Talk_AFailedTurn_AnswersTheFailure()
    {
        Opened();
        Replies("This design turn failed before an answer was produced: the sandbox did not start");

        var (text, isError) = await _rig.TalkAsync(new { message = "Go", conversation = "d-1" });

        isError.Should().BeFalse();
        text.Should().Be("This design turn failed before an answer was produced: the sandbox did not start\n\nconversation: d-1");
    }

    [Fact]
    public async Task Talk_ATurnThatHitItsCostCap_AnswersTheCapSentence()
    {
        Opened();
        var failure = "This design turn failed before an answer was produced: "
            + AgentSmith.Application.Services.CostCapStop.Describe(new AgentSmith.Contracts.Models.Configuration.CostCapValues(), 5.2m, 510_000);
        Replies(failure);

        var (text, _) = await _rig.TalkAsync(new { message = "Go", conversation = "d-1" });

        text.Should().Be($"{failure}\n\nconversation: d-1").And.Contain("pipeline_cost_cap");
    }

    [Fact]
    public async Task Talk_ACancelledTurn_AnswersThatItWasCancelled()
    {
        Opened();
        _rig.Routes.OnPost = (routes, _) => routes.Notice(AgentSmith.Server.Services.SpecDialog.SpecDialogTurnEnding.CancelledNotice);

        var (text, _) = await _rig.TalkAsync(new { message = "Go", conversation = "d-1" });

        text.Should().Be("This design turn was cancelled before it answered.\n\nconversation: d-1");
    }

    [Fact]
    public async Task Talk_ADecisionWhileATurnComputes_AnswersTheKeptDecisionLine()
    {
        Opened();
        _rig.Routes.Computing = true;
        _rig.Routes.OnPost = (routes, _) => routes.Notice("The draft was rejected.");

        var (text, _) = await _rig.TalkAsync(new { conversation = "d-1", decide = new { proposal_id = "p-7", decision = "reject" } });

        text.Should().Be("The draft was rejected.\n\nconversation: d-1");
    }

    [Fact]
    public async Task Talk_AConversationClosedAfterTheSend_SaysNoTurnRunsAtOnce()
    {
        _rig.WaitSeconds = 30;
        Opened();
        _rig.Routes.OnPost = (routes, _) => routes.Open = false;

        var (text, isError) = await _rig.TalkAsync(new { message = "hi", conversation = "d-1" });

        isError.Should().BeFalse("the message was accepted");
        text.Should().StartWith("Conversation d-1 is not open any more, so no turn runs for this message")
            .And.NotContain("still running");
        _rig.Routes.Reads.Should().BeLessThan(5, "a closed conversation ends the wait at once");
    }

    [Fact]
    public async Task Talk_AFirstCallThatNeverOpens_SaysItHasNotOpenedNotThatATurnRuns()
    {
        _rig.WaitSeconds = 1;
        _rig.Routes.NeverOpens = true;

        var (text, isError) = await _rig.TalkAsync(new { message = "Add a dark mode", project = "alpha" });

        isError.Should().BeFalse();
        text.Should().MatchRegex("^Conversation d-[0-9a-f]{16} has not opened yet, so no turn runs in it so far")
            .And.Contain("(dialogue.mcp_talk_wait_seconds)").And.NotContain("still running");
    }

    [Fact]
    public async Task Talk_AnOpenConversationWhoseTurnComputes_IsStillRunningEvenAfterAnEarlierNotice()
    {
        _rig.WaitSeconds = 1;
        Opened();
        _rig.Routes.Notice("Filed ALPHA-12.");
        _rig.Routes.OnPost = (routes, _) => routes.Computing = true;

        var (text, _) = await _rig.TalkAsync(new { message = "Go on", conversation = "d-1" });

        text.Should().StartWith("No reply yet: the turn is still running.", "a line from before the message answers nothing");
    }

    private const string InProgress =
        "Still working on the previous turn (scope **alpha**). Your message is recorded in the transcript and will inform the next turn.";

    // 2026-12-11-470dc: a still-running answer lists what the turn did after the cursor, how long it worked, and the cursor.
    [Fact]
    public async Task Talk_StillRunningWithSince_ListsOnlyWhatIsNew()
    {
        _rig.WaitSeconds = 1;
        Opened();
        _rig.Routes.Computing = true;
        _rig.Routes.ElapsedSeconds = 600;
        _rig.Routes.Steps.AddRange([
            ("tool", "write_file", "spec.yaml", 1), ("tool", "reviewer › read_file", "a.cs", 2),
            ("tool", "reviewer › grep", "Foo", 3), ("tool", "reviewer › read_file", "b.cs", 4),
            ("model", "reviewer › gpt", "Verdict: BUILD WITH CUTS", 5),
        ]);

        var (text, _) = await _rig.TalkAsync(new { conversation = "d-1", since = 1 });

        text.Should().Contain("The turn has worked for 600 seconds.")
            .And.Contain("- reviewer started\n- reviewer review verdict: BUILD WITH CUTS\n- 2 reads · 1 search")
            .And.EndWith("since: 5\nconversation: d-1");
        text.Should().NotContain("Draft file written", "the write was before the cursor");
    }

    [Fact]
    public async Task Talk_SinceWithoutAConversation_IsRefused()
    {
        var (text, isError) = await _rig.TalkAsync(new { message = "Hi", project = "alpha", since = 3 });

        isError.Should().BeTrue();
        text.Should().Contain("since names a step");
    }

    // 2026-12-11-470db: a conversation the page leads — taken over, or written in last — gets no message from talk.
    [Fact]
    public async Task Talk_APageLedConversation_AnswersTakenOverAndPostsNothing()
    {
        Opened();
        _rig.Routes.LedBy = "person";

        var (text, isError) = await _rig.TalkAsync(new { message = "Go on", conversation = "d-1" });

        isError.Should().BeFalse(text);
        _rig.Routes.Posts.Should().BeEmpty();
        text.Should().StartWith("Conversation d-1 was taken over in the dashboard").And.Contain("open a new conversation");
    }

    [Fact]
    public async Task Talk_TakenOverWhileItWaited_AnswersTakenOver()
    {
        _rig.WaitSeconds = 1;
        Opened();
        _rig.Routes.OnPost = (routes, _) => (routes.Computing, routes.LedBy) = (true, "person");

        var (text, _) = await _rig.TalkAsync(new { message = "Go on", conversation = "d-1" });

        text.Should().StartWith("Conversation d-1 was taken over in the dashboard");
    }

    private void Opened()
    {
        _rig.Routes.Open = true;
        _rig.Routes.Transcript.Add(("user", "Earlier"));
        _rig.Routes.Transcript.Add(("assistant", "An earlier reply."));
    }

    private void Replies(string reply) => _rig.Routes.OnPost = (routes, _) => routes.Transcript.Add(("assistant", reply));
}
