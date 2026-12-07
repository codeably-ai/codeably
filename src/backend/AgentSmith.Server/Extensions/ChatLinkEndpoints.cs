using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.ChatIdentity;
using Microsoft.AspNetCore.Mvc;
using static AgentSmith.Server.Services.Config.ConfigStudioWriteGuard;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153a: the link page's routes. Both under identity.read — every signed-in person holds it — and both
/// refuse a personal token: linking issues a token, and a token never mints one. The code travels in the path and is
/// looked up by its hash; neither answer carries a token secret.
/// </summary>
internal static class ChatLinkEndpoints
{
    internal static WebApplication MapChatLinkEndpoints(this WebApplication app)
    {
        app.MapGet("/api/chat-links/{code}", async (string code, HttpContext ctx,
                [FromServices] ChatLinkConfirmation links, CancellationToken ct) =>
            Answer(await links.PreviewAsync(ctx.User, code, ct)))
           .Needs(Permissions.IdentityRead);
        app.MapPost("/api/chat-links/{code}/confirm", async (string code, HttpContext ctx,
                [FromServices] ChatLinkConfirmation links, CancellationToken ct) =>
            Answer(await links.ConfirmAsync(ctx.User, code, Attribution(ctx).Actor, ct)))
           .Needs(Permissions.IdentityRead);
        return app;
    }

    private static IResult Answer(ChatLinkAnswer answer) => answer.Error is { } error
        ? Results.Json(new { error }, statusCode: answer.Status)
        : Results.Ok(answer.Link);
}
