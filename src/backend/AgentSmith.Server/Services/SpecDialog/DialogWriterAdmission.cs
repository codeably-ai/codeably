using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-12-11-470db: a message or decision into an open Work it out conversation claims it for its surface; the other
/// surface is answered 409 with the sentence naming who leads. A conversation not open yet is claimed once its first
/// message opened it (<see cref="DashboardDialogDispatcher"/>); a PoC conversation is the PoC chat's own claim.
/// </summary>
public sealed class DialogWriterAdmission(SpecDialogSessionRepository sessions, DialogWriterClaims claims)
{
    public async Task<IResult?> AdmitAsync(string dialogId, TurnSurface surface, CancellationToken ct)
    {
        if (await WorkItOutAsync(dialogId, ct) is not { } sessionId) return null;
        var claim = await claims.ClaimAsync(sessionId, surface, ct);
        if (claim.Won || !claim.Exists) return null;
        var leader = await claims.LeaderAsync(sessionId, ct) ?? DialogWriterClaims.Agent;
        return Results.Json(new { error = DialogWriterClaims.Led(leader), leader }, statusCode: StatusCodes.Status409Conflict);
    }

    /// <summary>Take over: false when the dialog id holds no open Work it out conversation.</summary>
    public async Task<bool> TakeOverAsync(string dialogId, CancellationToken ct) =>
        await WorkItOutAsync(dialogId, ct) is { } sessionId && await claims.TakeOverAsync(sessionId, ct);

    private async Task<string?> WorkItOutAsync(string dialogId, CancellationToken ct) =>
        await sessions.GetOpenByThreadAsync(DispatcherDefaults.PlatformDashboard, dialogId, ct) is { } session
            && session.Origin != SpecDialogOrigin.Poc ? session.SessionId : null;
}
