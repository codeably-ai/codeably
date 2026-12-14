using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Server.Services.Sketches;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-14-666cb: the Sketches page's PoC door and a PoC sketch's share links, on pocs.write — the PoC conversations the
/// caller may read, and links made, listed and revoked by whoever may read the conversation
/// (<see cref="PocChatSketchEndpoints.ReachedAsync"/>, open or closed). Work it out's bodies, one share store; anything
/// the caller does not reach, or a share id of another conversation, is the empty 404.
/// </summary>
internal static class PocSketchShareEndpoints
{
    private const string Sketch = "/pocs/sketches/{sessionId}/{key}";

    internal static RouteGroupBuilder MapPocSketchShareEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/sketches", ListAsync).Needs(Permissions.PocsWrite);
        pocs.MapPost($"{Sketch}/{{version:int}}/shares", ShareAsync).Needs(Permissions.PocsWrite);
        pocs.MapGet($"{Sketch}/shares", SharesAsync).Needs(Permissions.PocsWrite);
        pocs.MapDelete("/pocs/sketches/{sessionId}/shares/{shareId:long}", RevokeAsync).Needs(Permissions.PocsWrite);
        return pocs;
    }

    internal static async Task<IResult> ListAsync(
        ClaimsPrincipal user, SketchLibrary library, PocChatAdmission admission, CancellationToken cancellationToken) =>
        Results.Ok(await library.PocAsync(user, admission, cancellationToken));

    internal static async Task<IResult> ShareAsync(
        ClaimsPrincipal user, string sessionId, string key, int version, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        SketchShares shares, CancellationToken cancellationToken) =>
        await PocChatSketchEndpoints.ReachedAsync(sessionId, user, sessions, admission, cancellationToken) is null ? Results.NotFound()
            : await shares.ShareAsync(sessionId, key, version, SpecDialogOwnership.PrincipalOf(user), cancellationToken) is { } made
                ? Results.Ok(made) : Results.NotFound();

    internal static async Task<IResult> SharesAsync(
        ClaimsPrincipal user, string sessionId, string key, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        SketchShares shares, CancellationToken cancellationToken) =>
        await PocChatSketchEndpoints.ReachedAsync(sessionId, user, sessions, admission, cancellationToken) is null ? Results.NotFound()
            : Results.Ok(await shares.ListAsync(sessionId, key, cancellationToken));

    internal static async Task<IResult> RevokeAsync(
        ClaimsPrincipal user, string sessionId, long shareId, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        SketchShares shares, CancellationToken cancellationToken) =>
        await PocChatSketchEndpoints.ReachedAsync(sessionId, user, sessions, admission, cancellationToken) is not null
            && await shares.RevokeAsync(sessionId, shareId, SpecDialogOwnership.PrincipalOf(user), cancellationToken)
            ? Results.NoContent() : Results.NotFound();
}
