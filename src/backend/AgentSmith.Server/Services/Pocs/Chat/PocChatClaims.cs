using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: one person writes in a PoC conversation at a time. A message claims it for its sender; a claim lapses
/// after pocs.chat.claim_idle_seconds without a message, and never while the conversation's turn runs (its run judged live
/// as the PoC run gate judges one). The holder's id answers a lost claim.
/// </summary>
internal sealed class PocChatClaims(PocChatClaimRepository claims, TicketProjects projects, TimeProvider clock)
{
    public Task<PocChatClaim> ClaimAsync(string sessionId, string principal, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var idle = TimeSpan.FromSeconds(projects.Config().Pocs.Chat.ClaimIdleSeconds);
        return claims.ClaimAsync(new PocChatClaimRequest(sessionId, principal, now.UtcTicks, (now - idle).UtcTicks, Lifecycle.RunLivenessReaper.StaleAfter), ct);
    }

    public static string Held(string holder) =>
        $"{holder} is writing in this PoC's conversation; read along, and write once they have been idle for "
        + $"{PocChatConfig.ClaimIdleSecondsKey}.";
}
