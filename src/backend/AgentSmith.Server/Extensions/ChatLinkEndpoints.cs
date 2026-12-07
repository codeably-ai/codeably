using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.ChatIdentity;
using Microsoft.AspNetCore.Mvc;
using static AgentSmith.Server.Services.Config.ConfigStudioWriteGuard;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-d153a: the link page's routes. Both under identity.read — every signed-in person holds it — and both
/// refuse a personal token: a confirmation grants a token, and a token never mints one. Neither answer carries a token
/// secret. 2026-12-07-8c7f: the code travels in the body, never in a path a proxy logs; the confirmation answers with
/// the six-digit code the chat account types to finish the link.
/// </summary>
internal static class ChatLinkEndpoints
{
    internal static WebApplication MapChatLinkEndpoints(this WebApplication app)
    {
        app.MapPost("/api/chat-links/preview", async ([FromBody] ChatLinkCodeRequest body, HttpContext ctx,
                [FromServices] ChatLinkConfirmation links, CancellationToken ct) =>
            Answer(await links.PreviewAsync(ctx.User, body.Code ?? string.Empty, ct)))
           .Needs(Permissions.IdentityRead);
        app.MapPost("/api/chat-links/confirm", async ([FromBody] ChatLinkCodeRequest body, HttpContext ctx,
                [FromServices] ChatLinkConfirmation links, CancellationToken ct) =>
            Answer(await links.ConfirmAsync(ctx.User, body.Code ?? string.Empty, Attribution(ctx).Actor, ct)))
           .Needs(Permissions.IdentityRead);
        return app;
    }

    private static IResult Answer(ChatLinkAnswer answer) => answer.Error is { } error
        ? Results.Json(new { error }, statusCode: answer.Status)
        : Results.Ok(answer.Link);
}
