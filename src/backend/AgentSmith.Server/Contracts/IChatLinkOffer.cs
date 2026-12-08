using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153a: offers a chat account the link to its dashboard sign-in. The link itself only ever goes into a
/// direct message; a channel gets a line asking for one. 2026-12-07-8c7f: the link alone links nothing — the account
/// finishes it in the same direct message by typing the code the confirmed page shows.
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

    /// <summary>
    /// 2026-12-07-8c7f: a direct message from the account. When it is the six-digit code the account's confirmation
    /// showed, it finishes the link and is answered — true, the message is handled; otherwise the link is offered as
    /// <see cref="OfferInDirectMessageAsync"/> does — false, the message goes on. Best effort: failures are logged.
    /// </summary>
    Task<bool> InDirectMessageAsync(ChatAccount account, string channelId, string text, CancellationToken ct);
}
