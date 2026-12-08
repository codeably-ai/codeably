using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>What a message did to the awaiting card: nothing (an ordinary message), decided it, was refused
/// with the card still awaiting, or found the card replaced and was told so.</summary>
public enum SpecDialogDecided
{
    No,
    Decided,
    Refused,
    Replaced,
}

/// <summary>
/// 2026-11-10-ccd9: an approve or reject decides the card the person SAW, named by its id — a button or the page's
/// composer. A message naming no card decides nothing. An id that is not the awaiting one decides nothing either: the
/// conversation is told and shown the current card again. Approve and reject each land as one compare-and-set, so a
/// second decision on the same card — another replica, another surface — finds it gone.
/// <para>Review fixes: an approval the conversation's shape refuses is told before anything is claimed, and one the sink
/// refuses after the claim goes back to awaiting.</para>
/// <para>2026-12-08-8126a: a configuration change approved from chat is refused before the claim, so it waits for the
/// dashboard.</para>
/// <para>2026-12-06-d153c: the chat thread's typed words, bound by its post time, left with the chat-platform sessions.</para>
/// </summary>
public sealed class SpecDialogDecisionPath(
    SpecDialogProposalState proposals,
    SpecDialogLatestOutcomeStore outcomes,
    IOutcomeSink sink,
    RatifiedMockStamp ratifiedMocks,
    SpecDialogOutcomeComposer composer,
    SpecDialogNotices notices,
    SpecDialogChatCard chatCards,
    Contracts.IChatThreadCards? threadCards = null, // 2026-12-06-d153b: a decided card loses its buttons in chat too
    DialogDeciderGrants? decider = null) // 2026-12-08-8126a: whether the deciding message came from chat
{
    internal const string Approved = "Approved";
    internal const string Rejected = "Rejected";

    /// <summary><paramref name="mayStartRuns"/> is the DECIDER's right, never the turn starter's.</summary>
    public async Task<SpecDialogDecided> DecideAsync(
        ConversationState state, SpecDialogDecision decision, string? proposalId, bool mayStartRuns, CancellationToken ct)
    {
        if (proposalId is null) return SpecDialogDecided.No;
        if (proposalId == await proposals.AwaitingIdAsync(state, ct)
            && await ApplyAsync(state, decision, proposalId, mayStartRuns, ct) is { } done) return done;
        await ReplacedAsync(state, ct);
        return SpecDialogDecided.Replaced;
    }

    /// <summary>Null when the compare-and-set found the card gone.</summary>
    private async Task<SpecDialogDecided?> ApplyAsync(
        ConversationState state, SpecDialogDecision decision, string id, bool mayStartRuns, CancellationToken ct)
    {
        if (decision == SpecDialogDecision.Rejected)
        {
            if (!await proposals.RejectAsync(state, id, ct)) return null;
            await notices.TellAsync(state, composer.ComposeRejected(), ct);
            await ClearCardAsync(state, id, Rejected, ct);
            return SpecDialogDecided.Decided;
        }
        if (await proposals.AwaitingAsync(state, outcomes, ct) is { } awaiting && awaiting.Id == id
            && (SpecDialogApprovalRefusal.Of(state, awaiting.Proposal)
                ?? SpecDialogApprovalRefusal.FromChat(awaiting.Proposal, decider?.ByChatAct == true)) is { } refusal)
        {
            await notices.SayAsync(state, refusal, ct);
            return SpecDialogDecided.Refused;
        }
        if (await proposals.ClaimAsync(state, id, ct) is not { } claimed) return null;
        // Only a person's ratification names a mock: stamped from the transcript as it stands now.
        if (await sink.AcceptAsync(state, await ratifiedMocks.StampAsync(state, claimed, ct), mayStartRuns, ct, id) == OutcomeAcceptance.Acted)
        {
            await ClearCardAsync(state, id, Approved, ct);
            return SpecDialogDecided.Decided;
        }
        await proposals.ReleaseAsync(state, id, ct);
        return SpecDialogDecided.Refused;
    }

    private Task ClearCardAsync(ConversationState state, string id, string outcome, CancellationToken ct) =>
        threadCards is null ? Task.CompletedTask : threadCards.ClearAsync(state, id, outcome, ct);

    private async Task ReplacedAsync(ConversationState state, CancellationToken ct)
    {
        var current = await proposals.AwaitingAsync(state, outcomes, ct);
        await notices.TellAsync(state, composer.ComposeReplaced(current is not null), ct);
        if (current is { } awaiting) await chatCards.PostAsync(state, awaiting.Proposal, awaiting.Id, ct);
    }
}
