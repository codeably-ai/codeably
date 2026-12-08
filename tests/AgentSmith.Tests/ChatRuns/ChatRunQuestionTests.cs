using System.Text.Json;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Series;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatRuns;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;

namespace AgentSmith.Tests.ChatRuns;

/// <summary>
/// 2026-12-06-d153e: how a bound run's question reaches its thread — with buttons only when a click can answer it, each
/// carrying the run and the question, and otherwise as information with the run's dashboard link.
/// </summary>
public sealed class ChatRunQuestionTests : IDisposable
{
    private static readonly ChatThread SlackThread = new("slack", "C1", "1700.01", "alice");
    private readonly ChatRunHarness _chat = new();

    public ChatRunQuestionTests() => _chat.Config.Dialogue.DashboardUrl = "https://agents.example/";

    public void Dispose() => _chat.Dispose();

    [Fact]
    public async Task ChatRunQuestion_LiveWithoutCheckpoint_PostedWithoutButtons()
    {
        await BoundRunAsync();
        _chat.LiveQuestions.Latest["run-1"] = Choice("q-7");

        await FollowAsync();
        await FollowAsync();

        _chat.Slack.Questions.Should().BeEmpty("the answer route needs the checkpoint, which is not written yet");
        _chat.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("How should the parser be fixed?")
            .And.Contain("https://agents.example/jobs/run-1");
    }

    [Fact]
    public async Task ChatRunQuestion_CheckpointAppears_ButtonsPosted()
    {
        await BoundRunAsync();
        _chat.LiveQuestions.Latest["run-1"] = Choice("q-7");
        await FollowAsync();

        await _chat.ParkAsync("run-1", Choice("q-7"));
        await FollowAsync();
        await FollowAsync();

        var (_, card) = _chat.Slack.Questions.Should().ContainSingle("the buttons are posted once").Subject;
        ChatRunQuestionKey.Parse(card.QuestionId).Should().Be(new ChatRunQuestionKey("run-1", "q-7"));
        Json(card).Should().Contain("\"value\":\"Split the module\"", "a choice answers by its label");
    }

    [Fact]
    public async Task ChatRunQuestion_Approval_ButtonsCarryLabels()
    {
        await BoundRunAsync();
        await _chat.ParkAsync("run-1", new DialogQuestion("q-8", QuestionType.Approval, "Ship it?", "Release 2 is ready.",
            [new DialogChoice("Make it a spec")], null, TimeSpan.FromHours(1)));

        await FollowAsync();

        var (_, card) = _chat.Slack.Questions.Should().ContainSingle().Subject;
        card.Choices.Should().BeNull("a run's approval is approve or reject; shapes belong to a proposal");
        Json(card).Should().Contain("\"value\":\"approve\"").And.Contain("\"value\":\"reject\"")
            .And.NotContain("optional comment", "the thread's next message goes to the conversation, not to the run");
        card.Context.Should().Be("Release 2 is ready.\nOpen it in codeably: https://agents.example/jobs/run-1");
        new TeamsQuestionCardBuilder().Build(card).ToJsonString().Should().Contain("\"answer\":\"approve\"")
            .And.Contain($"\"questionId\":\"{card.QuestionId}\"");
    }

    [Fact]
    public async Task ChatRunQuestion_SeriesLedRun_PostedWithoutButtons()
    {
        var at = DateTimeOffset.UtcNow;
        await _chat.Series.OpenAsync(new SeriesRunRecord("sr-1", "conv-1", ChatRunHarness.Project, "operator", true,
            SeriesRunStates.Running, [new SeriesTicket(ChatRunHarness.Ticket, "#42", "work", false, at)], at), default);
        await BoundRunAsync();
        await _chat.ParkAsync("run-1", Choice("q-9"));

        await FollowAsync();

        _chat.Slack.Questions.Should().BeEmpty("the series master answers a series-led run's question");
        _chat.Slack.Posts.Should().ContainSingle().Which.Text.Should().Contain("Answer it in codeably");
    }

    [Fact]
    public void TeamsQuestionCard_Choice_SendsLabel() =>
        new TeamsQuestionCardBuilder().Build(Choice("q-1")).ToJsonString()
            .Should().Contain("\"answer\":\"Split the module\"").And.NotContain("\"answer\":\"1\"");

    private async Task BoundRunAsync()
    {
        await ChatRunBindingTests.StartAsync(_chat, SlackThread, "run-1");
        _chat.SeedRun("run-1", "running", finished: false);
    }

    private Task FollowAsync() => _chat.Get<ChatRunFollower>().FollowOnceAsync(CancellationToken.None);

    private static string Json(DialogQuestion card) => JsonSerializer.Serialize(new SlackTypedQuestionBlockBuilder().Build(card));

    private static DialogQuestion Choice(string id) => new(
        id, QuestionType.Choice, "How should the parser be fixed?", null,
        [new DialogChoice("Patch in place"), new DialogChoice("Split the module")], null, TimeSpan.FromHours(1));
}
