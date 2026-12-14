using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Routes an incoming chat message. Named for Slack, serving every channel — Teams resolves this same class — so every
/// reply below answers on the platform it was handed. 2026-12-06-d153d: a thread that shows a conversation takes its
/// messages; a mention or a direct message anywhere else goes to the front desk; a plain channel message there is not
/// answered. No command is parsed out of the text any more. 2026-12-06-d153e: nor is a run's answer — a run question
/// is answered by its buttons or on the dashboard. 2026-12-07-dce3b: an error goes to the message's writer — in a
/// direct message there, anywhere else privately with a pointer in the message's thread, never at the channel's top.
/// 2026-12-14-666ce: a message for the front desk holding a known secret shape is answered with the guard's sentence, the
/// same way, and never reaches it; a linked thread's is refused by the messages route its conversation call goes to.
/// </summary>
public sealed class SlackMessageDispatcher(
    IChatFrontDesk frontDesk,
    ChatThreadAdapters threads,
    ILogger<SlackMessageDispatcher> logger,
    IChatLinkOffer linkOffer, // 2026-12-06-d153a: a direct message from an unlinked account carries the link
    IChatThreadWindow? window = null, // 2026-12-06-d153b: /spec and a linked thread reach Work it out as the person
    ChatThreads.ChatBusy? busy = null, // 2026-12-08-c513a: a message that failed shows no busy sign
    Application.Services.Secrets.MessageSecretGuard? secrets = null) // 2026-12-14-666ce: a known secret shape goes no further
{
    public async Task DispatchAsync(
        string text, string userId, string channelId, CancellationToken cancellationToken, string? threadId = null,
        string platform = DispatcherDefaults.PlatformSlack,
        ChatEventKind kind = ChatEventKind.ChannelMessage, // 2026-12-06-d153d: Slack's event, Teams' conversation type
        string? userName = null, string? tenant = null, // 2026-12-07-dce3b: Teams' channelData.tenant.id
        string? messageId = null) // 2026-12-08-c513a: Slack's event ts, Teams' activity id
    {
        var message = new ChatThreadMessage(
            platform, channelId, threadId, userId, text, kind == ChatEventKind.DirectMessage, userName, tenant, messageId);
        try
        {
            if (message.IsDirectMessage && await linkOffer.InDirectMessageAsync(message.Account, channelId, text, cancellationToken))
                return; // 2026-12-07-8c7f: the code that finishes the account's link is that and nothing else
            if (window is not null && await window.TryMessageAsync(message, cancellationToken)) return; // 2026-12-06-d153b
            if (kind == ChatEventKind.ChannelMessage) return;
            // 2026-12-14-666ce: a linked thread's message is refused by the messages route the window calls; the front desk
            // is a model turn of its own, so a known secret shape is answered here and goes no further.
            if (secrets?.Refusal(text) is { } refused) await SendErrorSafeAsync(message, refused, cancellationToken);
            else await frontDesk.TakeAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error dispatching message from {UserId} in {ChannelId}", userId, channelId);
            if (busy is not null) await busy.ClearAsync(ThreadOf(message), CancellationToken.None);
            await SendErrorSafeAsync(message, ex.Message, cancellationToken);
        }
    }

    private ChatThread ThreadOf(ChatThreadMessage message) => new(message.Platform, message.ChannelId,
        message.ThreadId ?? message.ChannelId, message.UserId, threads.ReplyEndpointFor(message.Platform, message.ChannelId));

    private async Task SendErrorSafeAsync(ChatThreadMessage message, string error, CancellationToken ct)
    {
        try
        {
            var thread = ThreadOf(message);
            if (message.IsDirectMessage) await threads.PostAsync(thread, $":x: {error}", ct);
            else if (!await threads.PostPrivatelyAsync(thread, message.Writer, $":x: {error}", message.Writer.Pointer(
                         "something went wrong with your message; I wrote the details to you in our direct chat."), ct))
                logger.LogWarning("The error for {UserId} in {ChannelId} reached nobody", message.UserId, message.ChannelId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send error to channel {ChannelId}", message.ChannelId);
        }
    }
}
