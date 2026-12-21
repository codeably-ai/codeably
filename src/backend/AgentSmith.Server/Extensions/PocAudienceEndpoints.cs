using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Audience;
using AgentSmith.Server.Services.Pocs.Import;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-20-7534e: who views a PoC, on the PoCs group — its Audience panel, the people to pick from, adding and removing a
/// viewer and confirming the privacy notice. pocs.write in the PoC's project, then decided on the PoC: its makers and
/// pocs.admin; anyone else, a viewer included, gets the empty 404. A change answers the panel as it now stands.
/// </summary>
internal static class PocAudienceEndpoints
{
    private const string Audience = "/pocs/{pocId:long}/audience";

    internal static RouteGroupBuilder MapPocAudienceEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet(Audience, ReadAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapGet($"{Audience}/candidates", CandidatesAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapPost($"{Audience}/viewers", AddAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapDelete($"{Audience}/viewers/{{viewerId:long}}", RemoveAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapPost($"{Audience}/confirm", ConfirmAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        return pocs.MapPocAccessRequestEndpoints();
    }

    internal static async Task<IResult> ReadAsync(long pocId, ClaimsPrincipal user, PocAudienceChanges changes, CancellationToken cancellationToken) =>
        Answer(await changes.ReadAsync(user, pocId, cancellationToken));

    internal static async Task<IResult> CandidatesAsync(
        long pocId, ClaimsPrincipal user, PocAudienceChanges changes, CancellationToken cancellationToken) =>
        await changes.CandidatesAsync(user, pocId, cancellationToken) is { } people
            ? Results.Ok(new { candidates = people }) : Results.NotFound();

    internal static async Task<IResult> AddAsync(
        long pocId, PocViewerRequest? request, ClaimsPrincipal user, PocAudienceChanges changes, CancellationToken cancellationToken) =>
        Answer(await changes.AddAsync(user, pocId, request, cancellationToken));

    internal static async Task<IResult> RemoveAsync(
        long pocId, long viewerId, ClaimsPrincipal user, PocAudienceChanges changes, CancellationToken cancellationToken) =>
        Answer(await changes.RemoveAsync(user, pocId, viewerId, cancellationToken));

    internal static async Task<IResult> ConfirmAsync(
        long pocId, PocPrivacyConfirmRequest? request, ClaimsPrincipal user, PocPrivacyConfirmations confirmations,
        CancellationToken cancellationToken) =>
        Answer(await confirmations.ConfirmAsync(user, pocId, request, cancellationToken));

    internal static IResult Answer((PocAudienceView? View, PocRefusal? Refusal) result) =>
        result.View is not null ? Results.Ok(result.View) : (result.Refusal ?? PocRefusal.NotFound).Answer();
}
