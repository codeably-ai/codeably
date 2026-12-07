using System.Text.Json.Nodes;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatRuns;
using AgentSmith.Server.Services.ChatThreads;
using AgentSmith.Tests.Server.ChatThreads;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>
/// 2026-12-06-d153e: a run question's button in Slack and its card in Teams answer the run the button names, through
/// <c>answer kind=run_question</c> as the linked person who clicked — however many runs the thread holds.
/// </summary>
public sealed class ChatRunInteractionTests : IDisposable
{
    private readonly ChatRunHarness _chat = new();
    private readonly ChatThreadRig _rig = new();
    private readonly RecordingHttpHandler _slackApi = new();

    public ChatRunInteractionTests() => _rig.Link("U9", "bob");

    public void Dispose()
    {
        _rig.Dispose();
        _chat.Dispose();
    }

    [Fact]
    public async Task ChatRunQuestionClick_AnswersThroughToolAsClicker()
    {
        await ParkAsync("run-1", "q-5");

        var outcome = await Clicks().ClickAsync(Click("run-1", "q-5", "yes"), null, default);

        outcome.Should().Be(ChatRunClickOutcome.Answered);
        var (person, tool, arguments) = _rig.Tools.Calls.Should().ContainSingle().Subject;
        person.Should().BeSameAs(_rig.Linked["U9"], "the clicker answers, not whoever the thread belongs to");
        tool.Should().Be("answer");
        arguments.Should().Contain("kind", "run_question").And.Contain("run_id", "run-1").And.Contain("text", "yes");
    }

    [Fact]
    public async Task ChatRunQuestionClick_SendsTheButtonsQuestionId()
    {
        await ParkAsync("run-1", "q-5");

        await Clicks().ClickAsync(Click("run-1", "q-5", "yes"), null, default);

        _rig.Tools.Calls.Should().ContainSingle().Which.Arguments.Should().Contain("question_id", "q-5",
            "the route refuses the click when the run parks on a new question after the check (2026-12-07-dce3a)");
    }

    [Fact]
    public async Task ChatRunQuestionClick_OlderOfTwoRuns_AnswersThatRun()
    {
        await ParkAsync("run-1", "q-5");
        await ParkAsync("run-2", "q-6");

        await Clicks().ClickAsync(Click("run-1", "q-5", "approve"), null, default);

        _rig.Tools.Calls.Should().ContainSingle().Which.Arguments["run_id"].Should().Be("run-1");
    }

    [Fact]
    public async Task ChatRunQuestionClick_QuestionNoLongerAsked_AnswersNothing()
    {
        await ParkAsync("run-1", "q-new");

        var outcome = await Clicks().ClickAsync(Click("run-1", "q-old", "yes"), null, default);

        outcome.Should().Be(ChatRunClickOutcome.Declined);
        _rig.Tools.Calls.Should().BeEmpty("a late click must not answer the run's newer question");
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("no longer waits");
    }

    [Fact]
    public async Task ChatRunQuestionClicks_UnlinkedClickWithoutDashboardAddress_IsToldWhereToSetIt()
    {
        await ParkAsync("run-1", "q-5");
        _rig.DashboardUrl = null;

        await Clicks().ClickAsync(new ChatThreadClick("slack", "C1", "1700.01", "U7",
            new ChatRunQuestionKey("run-1", "q-5").Value, "yes"), null, default);

        _rig.Tools.Calls.Should().BeEmpty("an unlinked account answers nothing");
        _rig.Slack.Posts.Should().ContainSingle().Which.Text.Should()
            .Contain("Settings > Workflow > Dialogue > Dashboard address");
    }

    [Fact]
    public async Task SlackButton_OnARunQuestion_AnswersAndClearsTheButtons()
    {
        await ParkAsync("run-1", "q-5");
        var key = new ChatRunQuestionKey("run-1", "q-5").Value;
        var payload = JsonNode.Parse(
            $$"""{"user":{"id":"U9"},"message":{"ts":"1700.09","thread_ts":"1700.01"},"actions":[{"block_id":"{{key}}"}]}""")!;

        await SlackHandler().HandleAsync("C1", key, "yes", payload, default);

        _rig.Tools.Calls.Should().ContainSingle();
        _slackApi.Requests.Should().Contain(r => r.Url.EndsWith("chat.update"), "the buttons give way to the answer");
    }

    [Fact]
    public async Task TeamsCard_OnARunQuestion_AnswersWithItsComment()
    {
        await ParkAsync("run-1", "q-6");
        var value = JsonNode.Parse(
            $$"""{"questionId":"{{new ChatRunQuestionKey("run-1", "q-6").Value}}","answer":"approve","comment":"ship it"}""")!;

        await new TeamsInteractionHandler(TeamsAdapter(), NullLogger<TeamsInteractionHandler>.Instance, runQuestions: Clicks())
            .HandleAsync("19:conv", "U9", value, default);

        _rig.Tools.Calls.Should().ContainSingle().Which.Arguments.Should().Contain("comment", "ship it");
    }

    [Fact]
    public void SlackPayloadExtractor_ButtonValue_IsTheAnswer()
    {
        var payload = JsonNode.Parse(
            """{"channel":{"id":"C1"},"actions":[{"action_id":"run-question|run-1|q-5:1","value":"Split: the module"}]}""")!;

        SlackPayloadExtractor.ExtractInteractionFields(payload)
            .Should().Be(("C1", "run-question|run-1|q-5", "Split: the module"));
    }

    private Task ParkAsync(string runId, string questionId) => _chat.ParkAsync(runId, new DialogQuestion(
        questionId, QuestionType.Confirmation, "Ship?", null, null, null, TimeSpan.FromHours(1)));

    private static ChatThreadClick Click(string runId, string questionId, string answer) =>
        new("slack", "C1", "1700.01", "U9", new ChatRunQuestionKey(runId, questionId).Value, answer);

    private ChatRunQuestionClicks Clicks() => new(
        _rig.Tools, _rig.Person(), _chat.Get<IRunCheckpointStore>(), _rig.Threads, new ChatThreadReplies());

    private SlackInteractionHandler SlackHandler() => new(
        new SlackAdapter(
            new SlackApiClient(new HttpClient(_slackApi), new SlackAdapterOptions { BotToken = "t" },
                NullLogger<SlackApiClient>.Instance),
            new SlackTypedQuestionBlockBuilder(), new SlackMessageBlockBuilder(),
            NullLogger<SlackAdapter>.Instance),
        NullLogger<SlackInteractionHandler>.Instance, runQuestions: Clicks());

    private static TeamsAdapter TeamsAdapter() => new(
        null!, new TeamsTypedQuestionTracker(), null!, NullLogger<TeamsAdapter>.Instance);
}
