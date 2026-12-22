using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Connections.Delegated;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-20-7534d: Your connections, under identity.read, which every signed-in person holds — a person lists their own
/// delegated grants, connects one, allows a PoC to read it with their access or withdraws that, and revokes a grant (with its
/// consents and its token). Every route acts on the caller's own grants only; another's answers 404. GET
/// /poc-sign-in/consents, on the PoCs group, is the sign-in page's question for the consents a PoC still needs.
/// </summary>
internal static class DelegatedConnectionEndpoints
{
    private const string Base = "/api/identity/connections";

    internal static WebApplication MapDelegatedConnectionEndpoints(this WebApplication app)
    {
        app.MapGet(Base, async (ClaimsPrincipal user, DelegatedConnectionList list, CancellationToken ct) =>
            Results.Ok(await list.OfAsync(user, ct))).Needs(Permissions.IdentityRead);
        app.MapPost(Base + "/{connection}/connect", async (string connection, HttpContext http, DelegatedGrantWriter writer, CancellationToken ct) =>
            Done(await writer.ConnectAsync(http.User, PresentedCredential.Read(http), connection, ct))).Needs(Permissions.IdentityRead);
        app.MapPost(Base + "/{connection}/consents/{pocId:long}", async (string connection, long pocId, HttpContext http,
                DelegatedConsentWriter consents, CancellationToken ct) =>
            Allowed(await consents.AllowAsync(http.User, PresentedCredential.Read(http), connection, pocId, ct))).Needs(Permissions.IdentityRead);
        app.MapDelete(Base + "/{connection}/consents/{pocId:long}", async (string connection, long pocId, ClaimsPrincipal user,
                DelegatedConsentWriter consents, CancellationToken ct) =>
            await consents.WithdrawAsync(user, connection, pocId, ct) ? Results.NoContent() : Results.NotFound()).Needs(Permissions.IdentityRead);
        app.MapDelete(Base + "/grants/{id:long}", async (long id, ClaimsPrincipal user, DelegatedGrantWriter writer, CancellationToken ct) =>
            await writer.RevokeAsync(user, id, ct) ? Results.NoContent() : Results.NotFound()).Needs(Permissions.IdentityRead);
        return app;
    }

    internal static RouteGroupBuilder MapPocConsentPromptEndpoint(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/poc-sign-in/consents", async (long poc, ClaimsPrincipal user, PocConsentPrompts prompts, CancellationToken ct) =>
                await prompts.ForAsync(user, poc, ct) is { } asked ? Results.Ok(asked) : Results.NotFound())
            .Needs(Permissions.IdentityRead).WithMetadata(new UnnotedCaller());
        return pocs;
    }

    // 2026-12-21-09b1b: a consent whose first read Graph refused answers 200 with mailboxRefused, which offers Request access.
    private static IResult Allowed(DelegatedConsentOutcome outcome) =>
        outcome.Refusal is { } refusal ? refusal.Answer() : outcome.MailboxRefused ? Results.Ok(new { mailboxRefused = true }) : Results.NoContent();

    private static IResult Done(Services.Pocs.Import.PocRefusal? refusal) => refusal is null ? Results.NoContent() : refusal.Answer();
}
