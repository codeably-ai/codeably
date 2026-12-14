using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>
/// 2026-12-14-666cm: discards a Chat a PoC that has shaped no PoC — its opener closes it, its uploads are deleted and its
/// held build sandbox released; the transcript stays, as on every close. Nothing was pushed before shape_poc, so no run
/// is needed. The close holds the session's turn gate and is conditional on no PoC: a running turn, or a chat that shaped
/// a PoC meanwhile, answers 409. Anyone else gets the empty 404. A message admitted just before the discard whose turn enters
/// the gate just after it still runs on the closed chat — the remaining race SpecDialogDeletionEndpoints accepts too.
/// </summary>
internal sealed class PocChatDiscard(
    SpecDialogSessionRepository sessions, PocChatAdmission admission, SpecDialogTurnGate gate, IPocChatStore chats, IHeldSandboxRegister held,
    PocChatSessionRepository pocChats)
{
    public const string Running = "A turn is running in this chat; discard it once it has answered.";

    /// <summary>Whether a turn holds the gate of <paramref name="pocId"/>'s open conversation on this process — a draft's
    /// discard waits for it, as the chat's does.</summary>
    public async Task<bool> TurnRunsAsync(long pocId, CancellationToken ct) =>
        await pocChats.OpenOfPocAsync(pocId, ct) is { } open && gate.IsHeld(open.SessionId);
    public const string Shaped = "This chat has shaped a PoC; discard the PoC instead, which closes its chat.";

    public async Task<IResult> DiscardAsync(ClaimsPrincipal user, string dialogId, CancellationToken ct)
    {
        var session = await sessions.GetOpenByThreadAsync(DispatcherDefaults.PlatformDashboard, dialogId, ct);
        if (session is null || !await admission.MayReadAsync(user, session, ct)) return Results.NotFound();
        if (session.PocId is not null) return Refused(Shaped);
        if (!gate.TryEnter(session.SessionId)) return Refused(Running);
        try
        {
            if (!await chats.CloseUnshapedAsync(session.SessionId, ct)) return Refused(Shaped);
            await chats.DeleteUploadsAsync([session.SessionId], ct);
        }
        finally
        {
            gate.Exit(session.SessionId);
        }
        _ = held.ReleaseConversationAsync(session.SessionId, CancellationToken.None); // detached, as every close releases
        return Results.NoContent();
    }

    private static IResult Refused(string sentence) => Results.Json(new { error = sentence }, statusCode: StatusCodes.Status409Conflict);
}
