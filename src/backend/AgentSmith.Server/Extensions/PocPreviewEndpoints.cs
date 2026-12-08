using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Preview;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-07-77d3e: a PoC's preview app on the PoCs group (pocs.enabled off answers 404), for its makers only: pocs.write
/// and admission to the PoC, then PocActAccess.MayAct — anyone else gets the empty 404. GET preview/url answers the iframe
/// src with a short-lived signed token; POST preview/touch is the workspace's heartbeat (204); POST preview/wake queues a
/// wake when the preview is asleep (202 with the run) and answers an awake one at once (200).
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
        long pocId, ClaimsPrincipal user, PocRepository pocs, PocActAccess access, PocPreviewUrls urls, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(user, poc)) return Results.NotFound();
        var (answer, refusal) = await urls.ForAsync(poc, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }

    internal static async Task<IResult> TouchAsync(
        long pocId, ClaimsPrincipal user, PocRepository pocs, PocActAccess access, PocPreviewRepository previews, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(user, poc)) return Results.NotFound();
        await previews.TouchAsync(poc.Id, cancellationToken);
        return Results.NoContent();
    }

    internal static async Task<IResult> WakeAsync(
        long pocId, HttpContext http, PocRepository pocs, PocActAccess access, PocPreviewWakeLauncher launcher, CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(http.User, poc)) return Results.NotFound();
        var origin = http.Request.Headers.Origin.FirstOrDefault();
        var (answer, refusal) = await launcher.WakeAsync(poc, SpecDialogOwnership.PrincipalOf(http.User), origin, cancellationToken);
        if (answer is null) return refusal!.Answer();
        return answer.RunId is null ? Results.Ok(answer) : Results.Json(answer, statusCode: StatusCodes.Status202Accepted);
    }
}
