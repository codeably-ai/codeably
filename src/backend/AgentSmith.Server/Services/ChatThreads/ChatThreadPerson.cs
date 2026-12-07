using System.Security.Claims;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatIdentity;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: who acts in a thread — the person the chat account is linked to (d153a). An account that is not
/// linked gets d153a's channel line once; in a direct message the link itself was already offered.
/// </summary>
internal sealed class ChatThreadPerson(
    IChatPrincipals principals, IChatLinkOffer offer, ChatLinkAvailability availability, ChatThreadAdapters threads,
    ChatThreadReplies replies)
{
    /// <summary>The linked person, or null once the thread was told what is missing.</summary>
    public async Task<ClaimsPrincipal?> ResolveAsync(ChatThread thread, ChatAccount account, bool offered, CancellationToken ct)
    {
        if (!availability.CanResolve)
        {
            await threads.PostAsync(thread, replies.CannotLink(), ct);
            return null;
        }
        if (await principals.OfAsync(account.Platform, account.ChatUserId, ct) is { State: ChatLinkState.Linked, Principal: { } person })
            return person;
        if (!offered && await offer.ForChannelAsync(account, ct) is { } line) await threads.PostAsync(thread, line, ct);
        return null;
    }
}
