using AgentSmith.Contracts.Events;
using AgentSmith.Server.Services.Adapters;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.Extensions;

internal static class TeamsEndpoints
{
    internal static WebApplication MapTeamsEndpoints(this WebApplication app)
    {
        app.MapPost("/api/teams/messages", (Delegate)HandleTeamsActivityAsync).Anonymous("a Bot Framework JWT from a different authority authenticates this, not our scheme");
        return app;
    }

    internal static async Task<IResult> HandleTeamsActivityAsync(HttpContext ctx) // internal: 9ac8 tests post to it
    {
        var logger = ctx.RequestServices.GetRequiredService<ILoggerFactory>()
            .CreateLogger("AgentSmith.Server.TeamsActivity");

        var authHeader = ctx.Request.Headers.Authorization.ToString();
        var validator = ctx.RequestServices.GetRequiredService<TeamsJwtValidator>();

        if (!await validator.ValidateAsync(authHeader, ctx.RequestAborted))
        {
            logger.LogWarning("Teams JWT validation failed");
            await EmitChatAsync(ctx, channel: "?", messageType: "unknown",
                actioned: false, skipReason: "jwt-invalid");
            return Results.Unauthorized();
        }

        var body = await EndpointHelpers.ReadBodyAsync(ctx.Request);
        var json = JsonNode.Parse(body);
        if (json is null) return Results.BadRequest();

        var activityType = json["type"]?.GetValue<string>() ?? "";
        var conversationId = json["conversation"]?["id"]?.GetValue<string>() ?? "";
        var serviceUrl = json["serviceUrl"]?.GetValue<string>() ?? "";
        var fromId = json["from"]?["id"]?.GetValue<string>() ?? "";

        var adapter = ctx.RequestServices.GetRequiredService<TeamsAdapter>();
        if (!string.IsNullOrWhiteSpace(serviceUrl))
            adapter.RegisterServiceUrl(conversationId, serviceUrl);

        switch (activityType)
        {
            case "message" when TeamsCardSubmit.Of(json) is { } submit: // 2026-12-08-9ac8: an Action.Submit click
                await EmitChatAsync(ctx, channel: conversationId, messageType: "card-submit", actioned: true, skipReason: null);
                DispatchSubmit(submit, ctx, logger, fromId, conversationId);
                return Results.Ok();

            case "message":
                return await HandleMessageAsync(json, ctx, logger, fromId, conversationId);

            case "invoke" when json["value"] is { } value:
                DispatchSubmit(value, ctx, logger, fromId, conversationId);
                return Results.Json(new { status = 200 });
            case "invoke": return Results.Ok(); // an invoke without data answers nothing

            default:
                logger.LogDebug("Ignoring Teams activity type={Type}", activityType);
                await EmitChatAsync(ctx, channel: conversationId, messageType: activityType,
                    actioned: false, skipReason: "non-message-activity");
                return Results.Ok();
        }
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
                Source: "chat:teams",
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

    private static async Task<IResult> HandleMessageAsync(
        JsonNode json, HttpContext ctx, ILogger logger,
        string fromId, string conversationId)
    {
        var text = json["text"]?.GetValue<string>()?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(text))
        {
            await EmitChatAsync(ctx, channel: conversationId, messageType: "message",
                actioned: false, skipReason: "empty-text");
            return Results.Ok();
        }

        text = StripTeamsMention(text, json);
        logger.LogInformation("Teams message from {FromId} in {ConversationId}: {Text}",
            fromId, conversationId, text.WithoutChatLinkCodes()); // 2026-12-07-8c7f: never a link's six-digit code
        await EmitChatAsync(ctx, channel: conversationId, messageType: "message",
            actioned: true, skipReason: null);

        var scopeFactory = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>();
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider
                    .GetRequiredService<SlackMessageDispatcher>()
                    .DispatchAsync(text, fromId, conversationId, CancellationToken.None, conversationId,
                        Services.DispatcherDefaults.PlatformTeams, TeamsActivitySender.KindOf(json), TeamsActivitySender.Name(json),
                        TeamsActivitySender.Tenant(json), json["id"]?.GetValue<string>()); // d153a, d153d, dce3b; c513a: the busy mark
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Teams fire-and-forget dispatch failed");
            }
        });

        return Results.Ok();
    }

    // The one path for a card's data, whether Teams sent it as an invoke or as a message (2026-12-08-9ac8).
    private static void DispatchSubmit(JsonNode value, HttpContext ctx, ILogger logger, string fromId, string conversationId)
    {
        logger.LogInformation("Teams card submit from {FromId} in {ConversationId}", fromId, conversationId);
        var scopeFactory = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>();
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider
                    .GetRequiredService<TeamsInteractionHandler>()
                    .HandleAsync(conversationId, fromId, value, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Teams interaction handling failed");
            }
        });
    }

    private static string StripTeamsMention(string text, JsonNode activity)
    {
        var entities = activity["entities"]?.AsArray();
        if (entities is null) return text;

        foreach (var entity in entities)
        {
            if (entity?["type"]?.GetValue<string>() != "mention") continue;

            var mentioned = entity?["text"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(mentioned))
                text = text.Replace(mentioned, "", StringComparison.OrdinalIgnoreCase).Trim();
        }

        return text;
    }
}
