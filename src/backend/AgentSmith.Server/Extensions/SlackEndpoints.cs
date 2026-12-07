using AgentSmith.Server.Services.Adapters;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// The Slack routes: events and button clicks. 2026-12-06-d153d: the slash command's modal (/slack/commands) and its
/// selects (/slack/options) are gone — a sentence to the bot reaches the front desk instead.
/// </summary>
internal static class SlackEndpoints
{
    internal static WebApplication MapSlackEndpoints(this WebApplication app)
    {
        app.MapPost("/slack/events", (Delegate)SlackEventEndpointHandler.HandleAsync).Anonymous("Slack signs the event delivery");
        app.MapPost("/slack/interact", (Delegate)HandleSlackInteractAsync).Anonymous("Slack signs the interaction payload");
        return app;
    }

    private static async Task<IResult> HandleSlackInteractAsync(HttpContext ctx)
    {
        var verifier = SlackSignatureVerifier.For(ctx.RequestServices);

        if (!await verifier.VerifyAsync(ctx.Request, ctx.RequestAborted))
            return Results.Unauthorized();

        var body = await EndpointHelpers.ReadBodyAsync(ctx.Request);
        var form = System.Web.HttpUtility.ParseQueryString(body);
        var payloadJson = form["payload"];
        if (string.IsNullOrWhiteSpace(payloadJson)) return Results.BadRequest();

        var json = JsonNode.Parse(payloadJson);
        if (json is null) return Results.BadRequest();

        return json["type"]?.GetValue<string>() == "block_actions" ? HandleBlockActions(json, ctx) : Results.Ok();
    }

    private static IResult HandleBlockActions(JsonNode json, HttpContext ctx)
    {
        var (channelId, questionId, answer) = SlackPayloadExtractor.ExtractInteractionFields(json);
        if (questionId is null) return Results.Ok();
        var scopeFactory = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>();
        _ = Task.Run(async () =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider
                .GetRequiredService<SlackInteractionHandler>()
                .HandleAsync(channelId, questionId, answer, json, CancellationToken.None);
        });

        return Results.Ok();
    }
}
