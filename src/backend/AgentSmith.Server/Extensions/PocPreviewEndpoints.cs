using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Preview;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-07-77d3e: a PoC's preview app on the PoCs group (pocs.enabled off answers 404), for its makers only: pocs.write
/// and admission to the PoC, then PocActAccess.MayAct — anyone else gets the empty 404. GET preview/url answers the iframe
/// src with a short-lived signed token; POST preview/touch is the workspace's heartbeat (204); POST preview/wake queues a
/// wake when the preview is asleep (202 with the run) and answers an awake one at once (200). Each remembers the dashboard
/// origin it was asked from and renders an up preview again when that origin or its address changed since its last render.
/// </summary>
internal static class PocPreviewEndpoints
{
    internal static RouteGroupBuilder MapPocPreviewEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/{pocId:long}/preview/url", UrlAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapPost("/pocs/{pocId:long}/preview/touch", TouchAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapPost("/pocs/{pocId:long}/preview/wake", WakeAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> UrlAsync(
        long pocId, HttpContext http, PocRepository pocs, PocActAccess access, PocPreviewUrls urls, PocPreviewWakeLauncher launcher,
        CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(http.User, poc)) return Results.NotFound();
        await launcher.RefreshAsync(poc, SpecDialogOwnership.PrincipalOf(http.User), OriginOf(http.Request), cancellationToken);
        var (answer, refusal) = await urls.ForAsync(poc, http.User, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }

    internal static async Task<IResult> TouchAsync(
        long pocId, HttpContext http, PocRepository pocs, PocActAccess access, PocPreviewRepository previews, PocPreviewWakeLauncher launcher,
        CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(http.User, poc)) return Results.NotFound();
        await previews.TouchAsync(poc.Id, cancellationToken);
        await launcher.RefreshAsync(poc, SpecDialogOwnership.PrincipalOf(http.User), OriginOf(http.Request), cancellationToken);
        return Results.NoContent();
    }

    /// <summary>The dashboard origin a request came from: its Origin header, else its Referer's (a same-origin GET carries no
    /// Origin).</summary>
    internal static string? OriginOf(HttpRequest request) =>
        request.Headers.Origin.FirstOrDefault() is { Length: > 0 } origin && origin != "null" ? origin : request.Headers.Referer.FirstOrDefault();

    internal static async Task<IResult> WakeAsync(
        long pocId, HttpContext http, PocRepository pocs, PocActAccess access, PocPreviewWakeLauncher launcher, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(http.User, poc)) return Results.NotFound();
        if (PocPreviewWakeLauncher.AwaitsFirstVersion(poc)) // 2026-12-10-1df7: its chat's seed wakes it, once its branch exists
        {
            await launcher.RefreshAsync(poc, SpecDialogOwnership.PrincipalOf(http.User), OriginOf(http.Request), cancellationToken);
            return Results.Ok(new PocPreviewAnswer(poc.Id, null, null));
        }
        var (answer, refusal) = await launcher.WakeAsync(poc, SpecDialogOwnership.PrincipalOf(http.User), OriginOf(http.Request), cancellationToken);
        if (answer is null) return refusal!.Answer();
        return answer.RunId is null ? Results.Ok(answer) : Results.Json(answer, statusCode: StatusCodes.Status202Accepted);
    }
}
