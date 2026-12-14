using AgentSmith.Contracts.Events;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services;
using AgentSmith.Server.Services.Adapters;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.Extensions;

internal static class SlackEventEndpointHandler
{
    internal static async Task<IResult> HandleAsync(HttpContext ctx)
    {
        var logger = ctx.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("AgentSmith.Server.SlackEvents");

        var verifier = SlackSignatureVerifier.For(ctx.RequestServices);

        if (!await verifier.VerifyAsync(ctx.Request, ctx.RequestAborted))
        {
            logger.LogWarning("Slack signature verification failed");
            await EmitChatAsync(ctx, channel: "?", messageType: "unknown",
                actioned: false, skipReason: "signature-invalid");
            return Results.Unauthorized();
        }

        var body = await EndpointHelpers.ReadBodyAsync(ctx.Request);
        logger.LogInformation("Slack event body ({Length} chars)", body.Length); // 2026-12-14-666ce: a message's text is never logged

        var json = JsonNode.Parse(body);
        if (json is null) return Results.BadRequest();

        var outerType = json["type"]?.GetValue<string>();
        if (outerType == "url_verification")
            return Results.Ok(new { challenge = json["challenge"]?.GetValue<string>() ?? string.Empty });

        if (outerType != "event_callback")
        {
            logger.LogWarning("Ignoring Slack event with type={Type}", outerType);
            await EmitChatAsync(ctx, channel: "?", messageType: outerType ?? "unknown",
                actioned: false, skipReason: "non-event-callback");
            return Results.Ok();
        }

        if (SlackPayloadExtractor.IsMentionCopy(json))
        {
            await EmitChatAsync(ctx, channel: json["event"]?["channel"]?.GetValue<string>() ?? "?", messageType: "message",
                actioned: false, skipReason: "mention-copy"); // 2026-12-06-d153d: its app_mention is taken instead
            return Results.Ok();
        }

        var (text, userId, channelId, threadId) = SlackPayloadExtractor.ExtractEventFields(json);
        var innerType = json["event"]?["type"]?.GetValue<string>() ?? "event_callback";
        if (string.IsNullOrWhiteSpace(text))
        {
            var eventNode = json["event"];
            logger.LogWarning("ExtractEventFields returned empty text. event_type={EventType}, bot_id={BotId}, subtype={Subtype}",
                eventNode?["type"]?.GetValue<string>(),
                eventNode?["bot_id"]?.GetValue<string>(),
                eventNode?["subtype"]?.GetValue<string>());
            await EmitChatAsync(ctx, channel: channelId ?? "?", messageType: innerType,
                actioned: false, skipReason: "empty-text");
            return Results.Ok();
        }

        if (json["event_id"]?.GetValue<string>() is { Length: > 0 } eventId // 2026-12-07-dce3c: a Slack retry is dispatched once
            && !await ctx.RequestServices.GetRequiredService<SlackEventReceipts>().FirstAsync(eventId))
        {
            logger.LogInformation("Skipping Slack event {EventId}, already taken (retry {RetryNum})", eventId, ctx.Request.Headers[DispatcherDefaults.SlackRetryNumHeader].ToString());
            await EmitChatAsync(ctx, channel: channelId ?? "?", messageType: innerType, actioned: false, skipReason: "retry-duplicate");
            return Results.Ok();
        }

        logger.LogInformation("Dispatching Slack message: {Chars} chars, user={UserId}, channel={ChannelId}", text.Length, userId, channelId); // 666ce
        await EmitChatAsync(ctx, channel: channelId ?? "?", messageType: innerType,
            actioned: true, skipReason: null);

        var scopeFactory = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>();
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider
                    .GetRequiredService<SlackMessageDispatcher>()
                    .DispatchAsync(text, userId, channelId ?? "?", CancellationToken.None,
                        threadId, DispatcherDefaults.PlatformSlack,
                        kind: SlackPayloadExtractor.KindOf(json), messageId: json["event"]?["ts"]?.GetValue<string>()); // d153d; c513a
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Fire-and-forget dispatch failed");
            }
        });

        return Results.Ok();
    }

    // p0173c: emit chat-channel ingestion as a SystemEvent. Metadata only —
    // no message text in the payload (security boundary, see decisions).
    private static async Task EmitChatAsync(
        HttpContext ctx, string channel, string messageType, bool actioned, string? skipReason)
    {
        var publisher = ctx.RequestServices.GetService<ISystemEventPublisher>();
        if (publisher is null) return;
        try
        {
            await publisher.PublishAsync(new ChatMessageReceivedEvent(
                Source: "chat:slack",
                Channel: channel,
                MessageType: messageType,
                Actioned: actioned,
                SkipReason: skipReason,
                Timestamp: DateTimeOffset.UtcNow));
        }
        catch
        {
            /* fire-and-warn — never break the HTTP response on a publish failure */
        }
    }
}
