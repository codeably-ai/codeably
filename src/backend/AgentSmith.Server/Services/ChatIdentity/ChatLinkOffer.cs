using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: offers the link. In a direct message an account that is not linked — or whose link ended — is sent
/// <c>{dialogue.dashboard_url}/link-chat?link=…</c>, once per working code; in a channel it is only asked, once ever,
/// to send a direct message, because a link posted where others read lets them bind the account to themselves.
/// </summary>
internal sealed class ChatLinkOffer(
    ChatLinkAvailability availability, IChatPrincipals principals, ChatLinkCodes codes, ChatLinkReplies replies,
    IServiceScopeFactory scopes, PlatformAdapters adapters, TimeProvider clock, ILogger<ChatLinkOffer> logger)
    : IChatLinkOffer
{
    internal const string PagePath = "/link-chat";

    public async Task OfferInDirectMessageAsync(ChatAccount account, string channelId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(account);
        try
        {
            await OfferAsync(account, channelId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The chat link could not be offered to {Platform} user {ChatUserId}",
                account.Platform, account.ChatUserId);
        }
    }

    public async Task<string?> ForChannelAsync(ChatAccount account, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(account);
        if (availability.LinkBase() is null || string.IsNullOrWhiteSpace(account.ChatUserId)) return null;
        if ((await principals.OfAsync(account.Platform, account.ChatUserId, ct)).State == ChatLinkState.Linked) return null;
        using var scope = scopes.CreateScope();
        var first = await scope.ServiceProvider.GetRequiredService<ChatLinkNoticeRepository>()
            .RecordFirstAsync(account.Platform, account.ChatUserId, clock.GetUtcNow(), ct);
        return first ? replies.ChannelLine(account.Platform) : null;
    }

    private async Task OfferAsync(ChatAccount account, string channelId, CancellationToken ct)
    {
        if (availability.LinkBase() is not { } site || string.IsNullOrWhiteSpace(account.ChatUserId)) return;
        var state = (await principals.OfAsync(account.Platform, account.ChatUserId, ct)).State;
        if (state == ChatLinkState.Linked) return;
        if (await codes.IssueAsync(account, ct) is not { } code) return;
        var url = $"{site}{PagePath}?link={Uri.EscapeDataString(code)}";
        try
        {
            await adapters.SendMessageAsync(account.Platform, channelId,
                replies.Offer(account.Platform, url, availability.CodeMinutes(), state == ChatLinkState.Ended), ct);
        }
        catch
        {
            await codes.ForgetAsync(code, CancellationToken.None); // never sent: the next message gets a new one
            throw;
        }
        logger.LogInformation("Offered the chat link to {Platform} user {ChatUserId}", account.Platform, account.ChatUserId);
    }
}
