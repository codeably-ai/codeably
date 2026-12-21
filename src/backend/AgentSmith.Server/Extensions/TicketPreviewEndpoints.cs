using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Previews;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-20-7534j: a ticket's branch preview on the PoCs group (pocs.enabled off answers 404), for anyone who reads runs in
/// the ticket's project (runs.read there; elsewhere the empty 404). A project without a preview block answers 404. GET
/// preview is its state; POST preview/wake wakes it (202 with the run, 200 when it is up; ?latest=true wakes an up one again
/// at the branch head); GET preview/url is the iframe src naming the reader; POST preview/touch is the page's heartbeat (204).
/// Each remembers the dashboard origin it was asked from.
/// </summary>
internal static class TicketPreviewEndpoints
{
    private const string Base = "/tickets/{project}/{ticketId}/preview";

    internal static RouteGroupBuilder MapTicketPreviewEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet(Base, StateAsync).Needs(Permissions.RunsRead).InProject(ProjectFrom.Route("project"));
        pocs.MapGet(Base + "/url", UrlAsync).Needs(Permissions.RunsRead).InProject(ProjectFrom.Route("project"));
        pocs.MapPost(Base + "/touch", TouchAsync).Needs(Permissions.RunsRead).InProject(ProjectFrom.Route("project"));
        pocs.MapPost(Base + "/wake", WakeAsync).Needs(Permissions.RunsRead).InProject(ProjectFrom.Route("project"));
        return pocs;
    }

    internal static async Task<IResult> StateAsync(string project, string ticketId, TicketPreviewLauncher launcher, CancellationToken cancellationToken)
    {
        var (answer, refusal) = await launcher.StateAsync(project, ticketId, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }

    internal static async Task<IResult> WakeAsync(
        string project, string ticketId, bool? latest, HttpContext http, TicketPreviewLauncher launcher, CancellationToken cancellationToken)
    {
        var (answer, refusal) = await launcher.WakeAsync(project, ticketId, SpecDialogOwnership.PrincipalOf(http.User),
            PocPreviewEndpoints.OriginOf(http.Request), latest == true, cancellationToken);
        if (answer is null) return refusal!.Answer();
        return answer.RunId is null ? Results.Ok(answer) : Results.Json(answer, statusCode: StatusCodes.Status202Accepted);
    }

    internal static async Task<IResult> UrlAsync(
        string project, string ticketId, HttpContext http, TicketPreviewPlaces places, PreviewPlaceRepository rows, TicketPreviewLauncher launcher,
        TicketPreviewUrls urls, CancellationToken cancellationToken)
    {
        if (places.Of(project, ticketId).Place is null || await rows.BranchAsync(project, ticketId, cancellationToken) is not { } row)
            return Results.NotFound();
        await launcher.RefreshAsync(row, SpecDialogOwnership.PrincipalOf(http.User), PocPreviewEndpoints.OriginOf(http.Request), false, cancellationToken);
        var (answer, refusal) = await urls.ForAsync(row, http.User, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }

    internal static async Task<IResult> TouchAsync(
        string project, string ticketId, HttpContext http, TicketPreviewPlaces places, PreviewPlaceRepository rows, TicketPreviewLauncher launcher,
        CancellationToken cancellationToken)
    {
        if (places.Of(project, ticketId).Place is null || await rows.BranchAsync(project, ticketId, cancellationToken) is not { } row)
            return Results.NotFound();
        await launcher.RefreshAsync(row, SpecDialogOwnership.PrincipalOf(http.User), PocPreviewEndpoints.OriginOf(http.Request), true, cancellationToken);
        return Results.NoContent();
    }
}
