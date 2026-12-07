using AgentSmith.Server.Contracts;
using AgentSmith.Server.Services.Handlers;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.ChatRuns;
using AgentSmith.Server.Services.SpecDialog;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// Parses an incoming chat message and routes the resolved intent to its handler. Named
/// for Slack, serving every channel — Teams resolves this same class — so every reply
/// below answers on the platform it was handed.
/// </summary>
public sealed class SlackMessageDispatcher(
    IntentEngine intentEngine,
    FixTicketIntentHandler fixHandler,
    ListTicketsIntentHandler listHandler,
    CreateTicketIntentHandler createHandler,
    InitProjectIntentHandler initHandler,
    SecurityReviewIntentHandler securityHandler,
    HelpHandler helpHandler,
    ClarificationStateManager clarificationState,
    SpecDialogRouter specDialogRouter,
    ChatRunAnswerRouter runAnswers,
    PlatformAdapters adapters,
    ILogger<SlackMessageDispatcher> logger,
    IChatLinkOffer linkOffer, // 2026-12-06-d153a: a direct message from an unlinked account carries the link
    IChatThreadWindow? window = null) // 2026-12-06-d153b: /spec and a linked thread reach Work it out as the person
{
    public async Task DispatchAsync(
        string text, string userId, string channelId, CancellationToken cancellationToken, string? threadId = null,
        string platform = DispatcherDefaults.PlatformSlack,
        DateTimeOffset? sentAt = null, // 2026-11-10-ccd9 review: the platform's own time, what a typed decision binds by
        bool isDirectMessage = false, // 2026-12-06-d153a: Slack channel_type im, Teams conversationType personal
        string? userName = null)
    {
        try
        {
            if (isDirectMessage && await linkOffer.InDirectMessageAsync(new(platform, userId, userName), channelId, text, cancellationToken))
                return; // 2026-12-07-8c7f: the code that finishes the account's link is that and nothing else
            // A run of this thread asking for free text takes the message as its answer.
            if (await runAnswers.TryAnswerFromMessageAsync(
                    new ChatThread(platform, channelId, threadId, userId), text, cancellationToken))
                return;
            var message = new ChatThreadMessage(platform, channelId, threadId, userId, text, isDirectMessage, userName);
            if (window is not null && await window.TryMessageAsync(message, cancellationToken)) return; // 2026-12-06-d153b
            // Spec-dialog branch (p0315a); 042eg: no permission. No chat session opens since d153b; d153c removes it.
            if (await specDialogRouter.TryRouteAsync(text, userId, channelId, threadId, platform, false, cancellationToken, sentAt: sentAt))
                return;
            var intent = await intentEngine.ParseAsync(text, userId, channelId, platform, cancellationToken);
            await RouteAsync(intent with { ThreadId = threadId }, channelId, platform, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error dispatching message from {UserId} in {ChannelId}", userId, channelId);
            await SendErrorSafeAsync(channelId, platform, ex.Message, cancellationToken);
        }
    }

    private async Task RouteAsync(
        ChatIntent intent, string channelId, string platform, CancellationToken ct)
    {
        switch (intent)
        {
            case FixTicketIntent fix:
                await fixHandler.HandleAsync(fix, ct);
                break;
            case ListTicketsIntent list:
                await listHandler.HandleAsync(list, ct);
                break;
            case CreateTicketIntent create:
                await createHandler.HandleAsync(create, ct);
                break;
            case InitProjectIntent init:
                await initHandler.HandleAsync(init, ct);
                break;
            case SecurityReviewIntent sec:
                await securityHandler.HandleAsync(sec, ct);
                break;
            case HelpIntent:
                await helpHandler.SendHelpAsync(platform, channelId, ct);
                break;
            case GreetingIntent:
                await helpHandler.SendGreetingAsync(platform, channelId, ct);
                break;
            case ErrorIntent error:
                await adapters.SendMessageAsync(
                    platform, channelId, $":x: {error.ErrorMessage}", ct);
                break;
            case ClarificationNeeded c:
                await HandleClarificationAsync(c, channelId, ct);
                break;
            default:
                await helpHandler.SendUnknownAsync(platform, channelId, intent.RawText, ct);
                break;
        }
    }

    private async Task HandleClarificationAsync(
        ClarificationNeeded c, string channelId, CancellationToken ct)
    {
        var pending = new PendingClarification(c.Suggestion, c.RawText, c.UserId);
        await clarificationState.SetAsync(c.Platform, channelId, pending, ct);
        await helpHandler.SendClarificationAsync(c.Platform, channelId, c.Suggestion, ct);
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
