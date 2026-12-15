using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Sketches;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-14-666cb: the Sketches page's Work it out door and the share links. The list is the caller's own Work it out
/// sketches (dialog.write, across the projects they hold it in); a share is made, listed and revoked by whoever may reach
/// the conversation (<see cref="SpecDialogOwnership.MayReachSessionAsync"/>, unchanged); anything else is the empty 404.
/// <para>
/// THE SHARED PAGE IS SERVED WITHOUT SIGN-IN, INLINE AND SANDBOXED. Under /api, the one prefix the dashboard host
/// forwards, so the link is on the dashboard's own domain; <c>Content-Security-Policy: sandbox allow-scripts
/// allow-forms</c> gives the page an opaque origin, so its scripts run and can reach nothing of the dashboard. Never
/// sniffed, never indexed, no referrer, never cached (a revoked link stops at once). An unknown or revoked token answers
/// one plain page.
/// </para>
/// </summary>
internal static class SketchEndpoints
{
    internal const string SharedPolicy = "sandbox allow-scripts allow-forms";
    internal const string GonePage =
        "<!doctype html><html lang=\"en\"><meta charset=\"utf-8\"><title>Sketch</title><p>This sketch is no longer available.</p></html>";

    private const string Mocks = "/api/spec-dialog/conversations/{sessionId}/mocks/{specId}";

    internal static WebApplication MapSketchEndpoints(this WebApplication app)
    {
        app.MapGet("/api/sketches", (Delegate)ListAsync).Needs(Permissions.DialogWrite).InProject(ProjectFrom.AcrossProjects);
        app.MapPost($"{Mocks}/{{version:int}}/shares", (Delegate)ShareAsync).Needs(Permissions.DialogWrite).InProject(ProjectFrom.Session);
        app.MapGet($"{Mocks}/shares", (Delegate)SharesAsync).Needs(Permissions.DialogWrite).InProject(ProjectFrom.Session);
        app.MapDelete("/api/spec-dialog/conversations/{sessionId}/shares/{shareId:long}", (Delegate)RevokeAsync)
            .Needs(Permissions.DialogWrite).InProject(ProjectFrom.Session);
        app.MapGet($"{SketchShares.SharedPath}{{token}}", (Delegate)SharedAsync)
            .Anonymous("a shared sketch is opened by people without an account");
        return app;
    }

    internal static async Task<IResult> ListAsync(
        ClaimsPrincipal user, SpecDialogOwnership ownership, CallerProjectScope scopes, SketchLibrary library, CancellationToken cancellationToken) =>
        Results.Ok(await library.WorkItOutAsync(ownership.OwnerOf(user), scopes.For(user, Permissions.DialogWrite), cancellationToken));

    internal static async Task<IResult> ShareAsync(
        ClaimsPrincipal user, string sessionId, string specId, int version, SpecDialogOwnership ownership, SketchShares shares,
        CancellationToken cancellationToken) =>
        !await ownership.MayReachSessionAsync(sessionId, ownership.OwnerOf(user), cancellationToken) ? Results.NotFound()
            : await shares.ShareAsync(sessionId, specId, version, ownership.OwnerOf(user), cancellationToken) is { } made
                ? Results.Ok(made) : Results.NotFound();

    internal static async Task<IResult> SharesAsync(
        ClaimsPrincipal user, string sessionId, string specId, SpecDialogOwnership ownership, SketchShares shares,
        CancellationToken cancellationToken) =>
        !await ownership.MayReachSessionAsync(sessionId, ownership.OwnerOf(user), cancellationToken) ? Results.NotFound()
            : Results.Ok(await shares.ListAsync(sessionId, specId, cancellationToken));

    internal static async Task<IResult> RevokeAsync(
        ClaimsPrincipal user, string sessionId, long shareId, SpecDialogOwnership ownership, SketchShares shares,
        CancellationToken cancellationToken) =>
        await ownership.MayReachSessionAsync(sessionId, ownership.OwnerOf(user), cancellationToken)
            && await shares.RevokeAsync(sessionId, shareId, ownership.OwnerOf(user), cancellationToken)
            ? Results.NoContent() : Results.NotFound();

    /// <summary>The shared version's page, or the one plain "no longer available" page.</summary>
    internal static async Task<IResult> SharedAsync(HttpContext http, string token, SketchShares shares, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        var page = await shares.PageAsync(token, cancellationToken);
        var headers = http.Response.Headers;
        headers.ContentSecurityPolicy = SharedPolicy;
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers["X-Robots-Tag"] = "noindex";
        headers.CacheControl = "no-store";
        return page is null
            ? Results.Content(GonePage, "text/html; charset=utf-8", statusCode: StatusCodes.Status404NotFound)
            : Results.Content(page, "text/html; charset=utf-8");
    }
}
