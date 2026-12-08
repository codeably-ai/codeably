using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// Puts a turn's typed terminal outcome before the person. An answer proposes nothing. A bug, spec,
/// epic, list or comment is stored as the proposal awaiting a decision and then shown — on the page, and
/// as a card in a chat thread showing the conversation.
/// <para>
/// 2026-11-10-ccd9: nothing waits and nothing expires. The proposal is stored BEFORE it is shown, so no
/// card exists that the row does not hold; a decision on it arrives later as a message carrying its id
/// and goes through <see cref="SpecDialogDecisionPath"/>. A proposal that replaces an awaiting one says so.
/// </para>
/// <para>
/// 2026-12-06-d153c: no notice declares an earlier card void — a shown turn never changes, and the page shows what
/// awaits. A chat thread showing the conversation has its older card's buttons cleared instead.
/// </para>
/// </summary>
public sealed class SpecDialogOutcomeFlow(
    SpecDialogProposalState proposals,
    SpecDialogReplyComposer replies,
    SpecDialogNotices notices,
    DashboardOutcomeChannel outcomeChannel,
    SpecDialogChatCard chatCards,
    ILogger<SpecDialogOutcomeFlow> logger,
    Contracts.IChatThreadCards? threadCards = null) // 2026-12-06-d153b: a withdrawn card loses its buttons in chat
{
    internal const string Withdrawn = "Withdrawn";

    /// <summary>
    /// <paramref name="stewarded"/>: the ticket steward led the turn. A proposal awaiting before it took over is
    /// cleared, so the series changes through edit_series alone and no stale card can be approved beside it.
    /// <paramref name="runId"/> keys the turn's own proposal row (2026-11-10-d854c).
    /// </summary>
    public async Task HandleAsync(
        ConversationState state, OutcomeProposal proposal, CancellationToken cancellationToken, bool stewarded = false,
        string? runId = null)
    {
        if (stewarded && await proposals.SupersedeAsync(state, cancellationToken) is { } superseded)
        {
            logger.LogInformation("The ticket steward leads spec-dialog session {SessionId}; its awaiting proposal is cleared", state.JobId);
            if (threadCards is not null) await threadCards.ClearAsync(state, superseded, Withdrawn, cancellationToken);
        }
        if (proposal is AnswerOutcome) return; // 2026-11-19-6b0bd: no draft is written mid-turn; a discard went first (7c42a)
        (string Id, string? Replaced) stored;
        try
        {
            stored = await proposals.StoreAwaitingAsync(state, proposal, runId, cancellationToken); // the run's own row (a0b6d)
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The proposal of spec-dialog session {SessionId} could not be stored — not shown", state.JobId);
            await notices.TellAsync(state, replies.ComposeTurnFailed("the proposal could not be stored, so it is not shown"), cancellationToken);
            return;
        }
        await outcomeChannel.ProposeAsync(state, proposal, cancellationToken, stored.Id);
        await chatCards.PostAsync(state, proposal, stored.Id, cancellationToken);
        logger.LogInformation("Outcome {Kind} for spec-dialog session {SessionId} awaits a decision as {ProposalId}",
            proposal.GetType().Name, state.JobId, stored.Id);
    }

    /// <summary>
    /// 2026-11-19-7c42a: the turn deleted its draft because the operator said to discard it — the awaiting proposal ends
    /// as a Discard click ended it, and the next turn starts with no draft. The page reads it from the agent's reply; a
    /// chat thread showing the conversation has the card's buttons cleared, so it is not left looking live.
    /// </summary>
    public async Task WithdrawIfDiscardedAsync(ConversationState state, OutcomeProposal outcome, CancellationToken cancellationToken)
    {
        if (outcome is not AnswerOutcome { Withdrawn: true }) return;
        if (await proposals.AwaitingIdAsync(state, cancellationToken) is not { } id) return;
        if (!await proposals.RejectAsync(state, id, cancellationToken)) return;
        logger.LogInformation("Spec-dialog session {SessionId} discarded its draft; proposal {ProposalId} is withdrawn", state.JobId, id);
        if (threadCards is not null) await threadCards.ClearAsync(state, id, Withdrawn, cancellationToken);
    }
}
