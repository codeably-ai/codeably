using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: whether this installation can link a chat account at all. A link is a personal token, so it needs
/// a token authority (someone to sign in), and a token store that can issue — a master key and a database; the
/// link is a page on the dashboard, so it needs <c>dialogue.dashboard_url</c>. Without any of them chat works as
/// before and offers no link. The configuration is read on every call, so a live change reaches the next message.
/// </summary>
internal sealed class ChatLinkAvailability(
    TokenAuthorityConfig auth, IPersonalTokenStore tokens, IConfigurationLoader loader, ServerContext server,
    AgentSmith.Application.Services.Dialogue.DashboardAddress address)
{
    /// <summary>Whether a chat account can resolve to a person: a token authority and a store that keeps tokens.</summary>
    public bool CanResolve => auth.IsUsable && tokens.Unavailable is null;

    /// <summary>The dashboard address a link is offered under, without a trailing slash; null when none can be.</summary>
    public string? LinkBase() =>
        CanResolve ? address.AddressOf(Dialogue()) : null; // 2026-12-21-4b12

    /// <summary>How long a code works: <c>dialogue.chat_link_minutes</c>, at least one.</summary>
    public int CodeMinutes() => Math.Max(1, Dialogue().ChatLinkMinutes);

    /// <summary>2026-12-07-8c7f: how many codes a confirmation takes: <c>dialogue.chat_link_attempts</c>, at least one.</summary>
    public int Attempts() => Math.Max(1, Dialogue().ChatLinkAttempts);

    private DialogueGlobalConfig Dialogue() => loader.LoadConfig(server.ConfigPath).Dialogue;
}
