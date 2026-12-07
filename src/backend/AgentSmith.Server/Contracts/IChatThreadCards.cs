using AgentSmith.Contracts.Models;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153b: a conversation's proposal card in the chat thread that shows it — one card per proposal, whose
/// buttons are cleared once it can no longer be decided. Best effort, like the rest of the mirror.
/// </summary>
public interface IChatThreadCards
{
    /// <summary>Posts the card of the awaiting proposal, clearing the buttons of the card it replaces.</summary>
    Task ProposeAsync(ConversationState state, OutcomeProposal proposal, string proposalId, CancellationToken ct);

    /// <summary>Clears the buttons of this proposal's card, saying what became of it.</summary>
    Task ClearAsync(ConversationState state, string proposalId, string outcome, CancellationToken ct);
}
