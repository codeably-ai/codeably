using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.ChatRuns;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Routes an incoming chat message. Named for Slack, serving every channel — Teams resolves this same class — so every
/// reply below answers on the platform it was handed. 2026-12-06-d153d: a thread that shows a conversation takes its
/// messages; a mention or a direct message anywhere else goes to the front desk; a plain channel message there is not
/// answered. No command is parsed out of the text any more.
/// </summary>
public sealed class SlackMessageDispatcher(
    ChatRunAnswerRouter runAnswers,
    IChatFrontDesk frontDesk,
    PlatformAdapters adapters,
    ILogger<SlackMessageDispatcher> logger,
    IChatLinkOffer linkOffer, // 2026-12-06-d153a: a direct message from an unlinked account carries the link
    IChatThreadWindow? window = null) // 2026-12-06-d153b: /spec and a linked thread reach Work it out as the person
{
    public async Task DispatchAsync(
        string text, string userId, string channelId, CancellationToken cancellationToken, string? threadId = null,
        string platform = DispatcherDefaults.PlatformSlack,
        ChatEventKind kind = ChatEventKind.ChannelMessage, // 2026-12-06-d153d: Slack's event, Teams' conversation type
        string? userName = null)
    {
        try
        {
            var isDirectMessage = kind == ChatEventKind.DirectMessage;
            if (isDirectMessage && await linkOffer.InDirectMessageAsync(
                    new ChatAccount(platform, userId, userName), channelId, text, cancellationToken))
                return; // 2026-12-07-8c7f: the code that finishes the account's link is that and nothing else
            // A run of this thread asking for free text takes the message as its answer.
            if (await runAnswers.TryAnswerFromMessageAsync(
                    new ChatThread(platform, channelId, threadId, userId), text, cancellationToken))
                return;
            var message = new ChatThreadMessage(platform, channelId, threadId, userId, text, isDirectMessage, userName);
            if (window is not null && await window.TryMessageAsync(message, cancellationToken)) return; // 2026-12-06-d153b
            if (kind != ChatEventKind.ChannelMessage) await frontDesk.TakeAsync(message, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error dispatching message from {UserId} in {ChannelId}", userId, channelId);
            await SendErrorSafeAsync(channelId, platform, ex.Message, cancellationToken);
        }
    }

    private async Task SendErrorSafeAsync(
        string channelId, string platform, string message, CancellationToken ct)
    {
        try
        {
            await adapters.SendMessageAsync(platform, channelId, $":x: {message}", ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send error to channel {ChannelId}", channelId);
        }
    }
}
