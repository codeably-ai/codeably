using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-11-10-ccd9: the approval card a conversation is shown — pushed once, never waited on. Its question id
/// IS the proposal id, so a click names the card it was made on. 2026-12-06-d153c: the page's push alone; a chat
/// thread showing the conversation gets its card from <see cref="DashboardOutcomeChannel"/>.
/// </summary>
public sealed class SpecDialogChatCard(SpecDialogMessenger messenger, SpecDialogOutcomeComposer composer)
{
    /// <summary>The approval card of proposal <paramref name="id"/>, never expiring: its question id is the proposal id.</summary>
    public DialogQuestion CardOf(ConversationState state, OutcomeProposal proposal, string id) =>
        new(id, QuestionType.Approval,
            composer.ComposeConfirmation(proposal).In(SpecDialogMarkup.For(state.Platform)), Context: null,
            Choices: OutcomeShapes.For(proposal, bound: state.TicketKey is not null), DefaultAnswer: "", TimeSpan.Zero);

    /// <summary>The page's card is a push that blocks nothing; a reload rebuilds it from the row.</summary>
    public Task PostAsync(ConversationState state, OutcomeProposal proposal, string id, CancellationToken ct) =>
        messenger.AskQuestionAsync(state.Platform, state.ChannelId, state.ThreadId!, CardOf(state, proposal, id), ct);
}
