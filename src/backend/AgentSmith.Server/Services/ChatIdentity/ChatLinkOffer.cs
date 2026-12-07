using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;

namespace AgentSmith.Server.Services.ChatIdentity;

/// <summary>
/// 2026-12-06-d153a: offers the link. In a direct message an account that is not linked — or whose link ended — is sent
/// <c>{dialogue.dashboard_url}/link-chat#link=…</c>, once per working code; in a channel it is only asked, once ever,
/// to send a direct message. 2026-12-07-8c7f: the code rides in the fragment, which no server and no proxy log sees,
/// and the same direct message takes the six-digit code that finishes the link.
/// </summary>
internal sealed class ChatLinkOffer(
    ChatLinkAvailability availability, IChatPrincipals principals, ChatLinkCodes codes, ChatLinkReplies replies,
    IServiceScopeFactory scopes, PlatformAdapters adapters, TimeProvider clock, ILogger<ChatLinkOffer> logger,
    ChatLinkCompletion completion) : IChatLinkOffer
{
    internal const string PagePath = "/link-chat";
    private const string Unfinished = "this server failed while finishing it. Send me another message for a new link.";

    public async Task<bool> InDirectMessageAsync(ChatAccount account, string channelId, string text, CancellationToken ct)
    {
        if (await TryCompleteAsync(account, channelId, text, ct)) return true;
        await OfferInDirectMessageAsync(account, channelId, ct);
        return false;
    }

    private async Task<bool> TryCompleteAsync(ChatAccount account, string channelId, string text, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(account);
        ChatLinkCompletionResult? result;
        try
        {
            result = await completion.CompleteAsync(account, text, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Only six digits get this far: they are answered, never passed on as a message.
            logger.LogWarning(ex, "A chat link could not be completed for {Platform} user {ChatUserId}", account.Platform, account.ChatUserId);
            result = new ChatLinkCompletionResult(ChatLinkCompletionOutcome.Failed, Detail: Unfinished);
        }
        if (result is null) return false;
        await TellAsync(account, channelId, replies.Completion(account.Platform, result), ct);
        return true;
    }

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
        var url = $"{site}{PagePath}#link={Uri.EscapeDataString(code)}";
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

    // The account is linked (or not) whatever becomes of the answer, so a failed reply is logged, not thrown.
    private async Task TellAsync(ChatAccount account, string channelId, string text, CancellationToken ct)
    {
        try
        {
            await adapters.SendMessageAsync(account.Platform, channelId, text, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The chat link answer could not be sent to {Platform} user {ChatUserId}", account.Platform, account.ChatUserId);
        }
    }
}
