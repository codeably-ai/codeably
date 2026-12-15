using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-12-11-470db: one writer at a time in a Work it out conversation — the PoC chat's claim (<see cref="PocChatClaimRepository"/>),
/// held by a SURFACE instead of a person: the page (a person, in the dashboard or a chat thread) or an agent over MCP talk or A2A (2026-12-15-4d80a).
/// The surface that writes holds it; it never lapses, and only Take over moves it from the agent to the page.
/// </summary>
public sealed class DialogWriterClaims(PocChatClaimRepository claims, TimeProvider clock)
{
    /// <summary>The leader an agent's claim reads as.</summary>
    public const string Agent = "agent";

    /// <summary>The leader the page's claim reads as.</summary>
    public const string Person = "person";

    private const string Prefix = "surface:";

    public Task<PocChatClaim> ClaimAsync(string sessionId, TurnSurface surface, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcTicks;
        // A cutoff no claim time is below: a surface's claim never lapses by idling.
        return claims.ClaimAsync(new PocChatClaimRequest(sessionId, HolderOf(surface), now, long.MinValue, TimeSpan.Zero), ct);
    }

    /// <summary>Take over: the page holds the conversation from now, whoever held it.</summary>
    public Task<bool> TakeOverAsync(string sessionId, CancellationToken ct) =>
        claims.HandOverAsync(sessionId, HolderOf(TurnSurface.Person), clock.GetUtcNow().UtcTicks, ct);

    /// <summary><see cref="Agent"/> or <see cref="Person"/>; null while no surface holds the conversation.</summary>
    public async Task<string?> LeaderAsync(string sessionId, CancellationToken ct) =>
        LeaderOf(await claims.HolderAsync(sessionId, ct));

    /// <summary>The sentence a refused message is answered with.</summary>
    public static string Led(string leader) => leader == Agent
        ? "An agent leads this conversation over MCP or A2A. Read along, or take it over on the Work it out page."
        : "This conversation is led in the dashboard, where it was taken over. Open a new conversation to write in.";

    private static string HolderOf(TurnSurface surface) => Prefix + (surface == TurnSurface.Agent ? Agent : Person);

    private static string? LeaderOf(string? holder) =>
        holder is not null && holder.StartsWith(Prefix, StringComparison.Ordinal) ? holder[Prefix.Length..] : null;
}
