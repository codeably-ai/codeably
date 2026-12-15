using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-14-666cm: a draft PoC's discard (remove-draft) waits while a turn runs in its chat, since the removal would delete
/// the branch and the PoC under the live turn. A chat that shaped no PoC is deleted through DELETE pocs/chat/{dialogId}
/// (2026-12-12-7fb3), not here.
/// </summary>
internal sealed class PocChatDiscard(SpecDialogTurnGate gate, PocChatSessionRepository pocChats)
{
    public const string Running = "A turn is running in this chat; discard it once it has answered.";

    /// <summary>Whether a turn holds the gate of <paramref name="pocId"/>'s open conversation on this process.</summary>
    public async Task<bool> TurnRunsAsync(long pocId, CancellationToken ct) =>
        await pocChats.OpenOfPocAsync(pocId, ct) is { } open && gate.IsHeld(open.SessionId);
}
