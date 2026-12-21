using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Audience;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-20-7534e: Request access, on the PoCs group. POST /poc-sign-in/access-requests is the refused view's: identity.read,
/// which every signed-in person holds, the caller is not noted (a viewer is nobody a maker or an admin picks from), and the
/// answer is the same 202 whatever became of the request. Accepting and declining one are its makers'.
/// </summary>
internal static class PocAccessRequestEndpoints
{
    private const string Request = "/pocs/{pocId:long}/audience/requests/{requestId:long}";

    internal static RouteGroupBuilder MapPocAccessRequestEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapPost("/poc-sign-in/access-requests", AskAsync).Needs(Permissions.IdentityRead).WithMetadata(new UnnotedCaller());
        pocs.MapPost($"{Request}/accept", AcceptAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapPost($"{Request}/decline", DeclineAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> AskAsync(
        PocAccessAsk? ask, ClaimsPrincipal user, PocAccessRequests requests, CancellationToken cancellationToken)
    {
        if (user.PersonalTokenId() is not null)
            return Results.Text("A personal access token cannot ask for access to a PoC; sign in with the browser.", "text/plain", statusCode: StatusCodes.Status403Forbidden);
        await requests.AskAsync(user, ask, cancellationToken);
        return Results.Accepted();
    }

    internal static async Task<IResult> AcceptAsync(
        long pocId, long requestId, ClaimsPrincipal user, PocAccessRequests requests, CancellationToken cancellationToken) =>
        PocAudienceEndpoints.Answer(await requests.AcceptAsync(user, pocId, requestId, cancellationToken));

    internal static async Task<IResult> DeclineAsync(
        long pocId, long requestId, ClaimsPrincipal user, PocAccessRequests requests, CancellationToken cancellationToken) =>
        PocAudienceEndpoints.Answer(await requests.DeclineAsync(user, pocId, requestId, cancellationToken));
}
