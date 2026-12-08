using System.Security.Claims;

namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153a: a chat account resolved to its person — the principal their link's personal token authenticates
/// as, or none, with the reason in <see cref="State"/>.
/// </summary>
public sealed record ChatPrincipal(ChatLinkState State, ClaimsPrincipal? Principal)
{
    public static ChatPrincipal Unlinked { get; } = new(ChatLinkState.Unlinked, null);

    public static ChatPrincipal Ended { get; } = new(ChatLinkState.Ended, null);

    public static ChatPrincipal Linked(ClaimsPrincipal principal) => new(ChatLinkState.Linked, principal);
}
