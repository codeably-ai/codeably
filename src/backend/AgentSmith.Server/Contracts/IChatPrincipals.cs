using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153a: resolves a chat account to the person it is linked to — the principal of the link's personal
/// token, read from the stored record on every call, so a revocation holds at once on every replica.
/// </summary>
public interface IChatPrincipals
{
    /// <summary>The linked person, or none when unlinked, revoked, expired or hashed under a retired master key.</summary>
    Task<ChatPrincipal> OfAsync(string platform, string chatUserId, CancellationToken ct);
}
