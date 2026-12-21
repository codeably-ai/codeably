using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.SignIn;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-20-7534a: the PoC sign-in broker on the PoCs group (pocs.enabled off answers 404). POST /poc-sign-in/code is the
/// sign-in page's: identity.read, which every signed-in person holds, and the caller is not noted. POST /poc-sign-in/exchange
/// is the guard's, anonymous because the guard proves itself with its own key. PUT /pocs/{pocId}/sign-in-mode is a maker's.
/// </summary>
internal static class PocSignInEndpoints
{
    internal static RouteGroupBuilder MapPocSignInEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapPost("/poc-sign-in/code", CodeAsync).Needs(Permissions.IdentityRead).WithMetadata(new UnnotedCaller());
        pocs.MapPost("/poc-sign-in/exchange", ExchangeAsync)
            .Anonymous("a PoC's guard proves itself with the key derived from its POC_GUARD_KEY, not with a token");
        pocs.MapPut("/pocs/{pocId:long}/sign-in-mode", ModeAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> CodeAsync(
        PocSignInCodeRequest? request, ClaimsPrincipal user, PocSignInCodes codes, CancellationToken cancellationToken)
    {
        var (answer, refusal) = await codes.IssueAsync(user, request, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }

    internal static async Task<IResult> ExchangeAsync(
        PocSignInExchangeRequest? request, HttpContext http, PocSignInExchange exchange, CancellationToken cancellationToken)
    {
        var (answer, refusal) = await exchange.ExchangeAsync(http.Request.Headers.Authorization.FirstOrDefault(), request, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }

    internal static async Task<IResult> ModeAsync(
        long pocId, PocSignInModeRequest? request, ClaimsPrincipal user, PocSignInModeChange change, CancellationToken cancellationToken)
    {
        var (answer, refusal) = await change.SetAsync(user, pocId, request?.Mode, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }
}
