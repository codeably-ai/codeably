using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.SpecDialog;
using FluentAssertions;

namespace AgentSmith.Tests.Server.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: the conversation's proposal is one card in the thread that shows it; a newer proposal and a decision
/// take the older card's buttons away, on Slack and on Teams alike.
/// </summary>
public sealed class ChatThreadCardTests : IDisposable
{
    private readonly ChatThreadRig _rig = new();

    public void Dispose() => _rig.Dispose();

    [Fact]
    public async Task ChatThreadMirror_Proposal_PostsOneCard()
    {
        var (state, _) = await ProposedAsync("slack");

        var card = _rig.Slack.Questions.Should().ContainSingle().Subject.Question;
        card.Type.Should().Be(QuestionType.Approval);
        card.QuestionId.Should().Be(await ProposalIdAsync(state));
        card.Context.Should().Contain("https://codeably.example/spec-dialog?open=");
    }

    [Fact]
    public async Task ChatThreadMirror_NewerCard_ClearsOlderButtons()
    {
        var (state, _) = await ProposedAsync("slack");

        await _rig.Harness().Flow().HandleAsync(state, Spec("p2"), default);

        _rig.Slack.Questions.Should().HaveCount(2);
        var cleared = _rig.Slack.Cleared.Should().ContainSingle().Subject;
        cleared.MessageId.Should().Be("m-1");
        cleared.Outcome.Should().Be("Replaced by a newer proposal");
        (await _rig.Links().ForThreadAsync("slack", "T1", default))!.CardProposalId.Should().Be(await ProposalIdAsync(state));
    }

    [Fact]
    public async Task ChatThreadMirror_StewardTakesOver_ClearsTheAwaitingCard()
    {
        var (state, _) = await ProposedAsync("slack");

        await _rig.Harness().Flow().HandleAsync(state, new AnswerOutcome(), default, stewarded: true);

        _rig.Slack.Cleared.Should().ContainSingle().Which.Outcome.Should().Be("Withdrawn");
    }

    [Fact]
    public async Task ChatThreadMirror_Reject_ClearsButtonsInTeams()
    {
        var (state, id) = await ProposedAsync("teams");

        var decided = await _rig.Harness().Decisions().DecideAsync(state, SpecDialogDecision.Rejected, id, false, default);

        decided.Should().Be(SpecDialogDecided.Decided);
        _rig.Teams.Cleared.Should().ContainSingle().Which.Outcome.Should().Be("Rejected");
        (await _rig.Links().ForThreadAsync("teams", "T1", default))!.CardProposalId.Should().BeNull();
    }

    // 2026-12-08-8126a: a configuration change is approved on the dashboard; the thread gets a line and the link, no buttons.
    [Fact]
    public async Task ChatThreadCards_ConfigProposal_PostsTheDashboardLineWithoutButtons()
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync();
        var state = await _rig.OpenDashboardAsync(dialog);

        await _rig.Harness().Flow().HandleAsync(state,
            new ConfigChangeOutcome([new ConfigChangeItem(ConfigChangeItem.Upsert, "connections", "github", "{}", null)]), default);

        _rig.Slack.Questions.Should().BeEmpty("no Approve button stands in chat for a configuration change");
        var line = _rig.Slack.Posts.Should().ContainSingle(p => p.Text.Contains("connections/github")).Subject.Text;
        line.Should().Contain(SpecDialogApprovalRefusal.ConfigFromChat).And.Contain("https://codeably.example/spec-dialog?open=")
            .And.NotContain("Approve to file");
        (await _rig.Links().ForThreadAsync("slack", "T1", default))!.CardProposalId.Should().BeNull();
    }

    private async Task<(ConversationState State, string ProposalId)> ProposedAsync(string platform)
    {
        _rig.Link("U1", "ada");
        var dialog = await _rig.LinkThreadAsync(platform: platform);
        var state = await _rig.OpenDashboardAsync(dialog);
        await _rig.Harness().Flow().HandleAsync(state, Spec("p1"), default);
        return (state, await ProposalIdAsync(state));
    }

    private async Task<string> ProposalIdAsync(ConversationState state) =>
        (await _rig.Harness().Outcomes.ReadAsync(DispatcherDefaults.PlatformDashboard, state.ThreadId, default)).ProposalId!;

    private static SpecOutcome Spec(string id) => new(new SpecDraft(id, $"goal of {id}", $"spec: {id}", []));
}
