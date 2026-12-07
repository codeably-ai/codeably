using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153a: offers a chat account the link to its dashboard sign-in. The link itself only ever goes into a
/// direct message — whoever opens it binds the account to their own sign-in; a channel gets a line asking for one.
/// </summary>
public interface IChatLinkOffer
{
    /// <summary>
    /// Sends the link in this direct message when the account is not linked (or its link ended) and no link it was sent
    /// still works. Best effort: a failure is logged, never thrown, so the message is handled as before.
    /// </summary>
    Task OfferInDirectMessageAsync(ChatAccount account, string channelId, CancellationToken ct);

    /// <summary>
    /// The one line asking an unlinked account for a direct message, for an act that needs a person; null once the
    /// account was told, when it is linked, or when this installation offers no link. Recorded as told when returned.
    /// </summary>
    Task<string?> ForChannelAsync(ChatAccount account, CancellationToken ct);
}
