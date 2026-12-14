using System.Security.Claims;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-14-666cc: a PoC conversation's sketches on pocs.write — a PoC maker holds no dialog.write, so Work it out's mock
/// routes are not theirs. Addressed by session id, as Work it out's are, so a closed conversation's sketch is still
/// served; each route asks <see cref="PocChatAdmission.MayReadAsync"/> and then runs Work it out's own body: the
/// screenshot, the page as a hardened attachment, and accept — the ratification (Build it like this). A session that is
/// no PoC conversation, or one the caller may not reach, answers the empty 404.
/// </summary>
internal static class PocChatSketchEndpoints
{
    private const string Sketch = "/pocs/sketches/{sessionId}/{key}";

    internal static RouteGroupBuilder MapPocChatSketchEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet($"{Sketch}/{{version:int}}/shot", ShotAsync).Needs(Permissions.PocsWrite);
        pocs.MapGet($"{Sketch}/{{version:int}}/html", HtmlAsync).Needs(Permissions.PocsWrite);
        pocs.MapPost($"{Sketch}/accept", AcceptAsync).Needs(Permissions.PocsWrite);
        return pocs;
    }

    internal static async Task<IResult> ShotAsync(
        HttpContext http, string sessionId, string key, int version, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        IConversationMockReader mocks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        return await ReachedAsync(sessionId, http.User, sessions, admission, cancellationToken) is null ? Results.NotFound()
            : await SpecDialogMockEndpoints.ServeShotAsync(http, sessionId, key, version, mocks, cancellationToken);
    }

    internal static async Task<IResult> HtmlAsync(
        HttpContext http, string sessionId, string key, int version, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        IConversationMockReader mocks, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        return await ReachedAsync(sessionId, http.User, sessions, admission, cancellationToken) is null ? Results.NotFound()
            : await SpecDialogMockEndpoints.ServeHtmlAsync(http, sessionId, key, version, mocks, cancellationToken);
    }

    /// <summary>Build it like this: the person accepts one version; see <see cref="MockRatification"/>. It writes into the
    /// conversation, so it needs an open one and passes the admission a message passes (the writer claim among it): an
    /// acceptance whose message cannot follow is never stored.</summary>
    internal static async Task<IResult> AcceptAsync(
        HttpContext http, string sessionId, string key, MockRatifyRequest body, SpecDialogSessionRepository sessions,
        PocChatAdmission admission, MockRatification ratification, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        ArgumentNullException.ThrowIfNull(body);
        if (await ReachedAsync(sessionId, http.User, sessions, admission, cancellationToken) is not { IsOpen: true } session)
            return Results.NotFound();
        if (await admission.AdmitAsync(http.User, session, cancellationToken) is { } refused) return refused;
        var result = await ratification.RatifyAsync(
            sessionId, key, body.Version, SpecDialogOwnership.PrincipalOf(http.User), cancellationToken);
        return result.Text is null ? Results.StatusCode(result.Status) : Results.Text(result.Text, statusCode: result.Status);
    }

    /// <summary>The PoC conversation <paramref name="sessionId"/>, open or closed, when the caller may reach it; null otherwise.</summary>
    internal static async Task<SpecDialogSession?> ReachedAsync(
        string sessionId, ClaimsPrincipal user, SpecDialogSessionRepository sessions, PocChatAdmission admission, CancellationToken ct)
    {
        var session = await sessions.GetBySessionOnPlatformAsync(Services.DispatcherDefaults.PlatformDashboard, sessionId, ct);
        return session is { Origin: SpecDialogOrigin.Poc } && await admission.MayReadAsync(user, session, ct) ? session : null;
    }
}
