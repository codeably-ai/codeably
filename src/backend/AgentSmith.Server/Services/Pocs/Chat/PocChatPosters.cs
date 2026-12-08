using System.Collections.Concurrent;
using System.Security.Claims;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: the person whose message runs a PoC conversation's turn, kept by conversation when the message is
/// admitted — shape_poc acts as that person (the per-person limit, the provisioning of their poc- project). Process-local
/// on purpose: a dashboard turn runs in the process that admitted its message.
/// </summary>
public sealed class PocChatPosters
{
    private readonly ConcurrentDictionary<string, ClaimsPrincipal> _posters = new(StringComparer.Ordinal);

    public void Remember(string conversationId, ClaimsPrincipal user) => _posters[conversationId] = user;

    public ClaimsPrincipal? Of(string conversationId) => _posters.TryGetValue(conversationId, out var user) ? user : null;
}
