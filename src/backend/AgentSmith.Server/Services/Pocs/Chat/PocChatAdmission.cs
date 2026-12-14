using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: a message into a PoC conversation — the PoC's owner, co-makers and pocs.admin may write in a shaped
/// one, its opener in one not shaped yet (403 otherwise); the message claims the conversation (409 naming the holder when
/// someone else holds it); and its poster is kept for shape_poc. Any other conversation is not this gate's to answer.
/// 2026-12-14-666cd: while the turn waits on a PoC variable question (request_variable) whose value the PoC does not hold
/// yet, a message is refused with 409 and the sentence saying where to store it — before it is stored or dispatched, since
/// the dispatch answers nothing. Both routes into a PoC conversation pass here.
/// </summary>
internal sealed class PocChatAdmission(
    SpecDialogSessionRepository sessions, PocRepository pocs, PocActAccess access, PocChatClaims claims, PocChatPosters posters,
    SpecDialogPendingQuestions pending, Application.Services.Pocs.Variables.PocVariableAnswer variables)
    : IPocConversationReach
{
    public async Task<IResult?> AdmitAsync(ClaimsPrincipal user, string threadId, CancellationToken ct)
    {
        var session = await sessions.GetOpenByThreadAsync(Services.DispatcherDefaults.PlatformDashboard, threadId, ct);
        return session is { Origin: SpecDialogOrigin.Poc } ? await AdmitAsync(user, session, ct) : null;
    }

    public async Task<IResult?> AdmitAsync(ClaimsPrincipal user, SpecDialogSession session, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(session);
        var principal = SpecDialogOwnership.PrincipalOf(user);
        if (!await MayReadAsync(user, session, ct)) return Results.StatusCode(StatusCodes.Status403Forbidden);
        if (await VariableNotYetAsync(session, ct) is { } notYet)
            return Results.Json(new { error = notYet }, statusCode: StatusCodes.Status409Conflict);
        var claim = await claims.ClaimAsync(session.SessionId, principal, ct);
        if (!claim.Won) return claim.Exists ? Results.Json(new { error = PocChatClaims.Held(claim.Holder!), holder = claim.Holder }, statusCode: StatusCodes.Status409Conflict) : Results.NotFound();
        posters.Remember(session.SessionId, user);
        return null;
    }

    /// <summary>2026-12-14-666cd: why the PoC variable question the turn waits on cannot be answered yet; null otherwise.</summary>
    private async Task<string?> VariableNotYetAsync(SpecDialogSession session, CancellationToken ct)
    {
        if (!pending.TryPeek(session.SessionId, out var asked) || asked.Question.PocVariable is not { } variable) return null;
        return session.PocId is { } pocId
            ? await variables.RefusalAsync(pocId, variable, asked.AskedAt, ct)
            : Application.Services.Pocs.Variables.PocVariableAnswer.NotYet(variable);
    }

    /// <summary>2026-12-07-77d3g: who may read a PoC conversation, and so write in it when they hold the claim — a shaped
    /// one's owner, co-makers and pocs.admin, an unshaped one's opener.</summary>
    public async Task<bool> MayReadAsync(ClaimsPrincipal user, SpecDialogSession session, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.Origin == SpecDialogOrigin.Poc && await MayReachAsync(user, session.UserId, session.PocId, ct);
    }

    /// <inheritdoc />
    public async Task<bool> MayReachAsync(ClaimsPrincipal? user, string openerId, long? pocId, CancellationToken ct)
    {
        if (user is null) return false;
        return pocId is { } id
            ? await pocs.FindAsync(id, ct) is { } poc && access.MayAct(user, poc)
            : openerId == SpecDialogOwnership.PrincipalOf(user);
    }
}
