using System.Security.Claims;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-07-77d3f: PoC conversations on the PoCs group. POST pocs/chat opens a new one in the caller's poc- project (no
/// PoC yet); POST pocs/{pocId}/chat opens or returns the PoC's one conversation, for its makers and pocs.admin (403
/// otherwise). Either takes an optional first message, which claims the conversation (409 naming the holder while someone
/// else writes) and runs the turn; 202 with the conversation then, 200 without a message.
/// 2026-12-07-77d3g: the workspace reads and writes a PoC conversation by its dialog id here, on pocs.write — a PoC maker
/// holds no dialog.write, so Work it out's view and message routes and its hub group are not theirs. GET pocs/chat/{dialogId}
/// answers the conversation's view (Work it out's own reader); POST pocs/chat/{dialogId} sends a message into it under the
/// same admission and writer claim. Anyone the conversation is not for gets the empty 404.
/// 2026-12-14-666ce: a message holding a known secret shape answers 422 on each POST before anything opens or is stored.
/// 2026-12-10-8f86: GET pocs/chat lists the caller's own open conversations that have shaped no PoC yet, for the PoC list.
/// 2026-12-12-7fb3: DELETE pocs/chat/{dialogId} deletes one of those through Work it out's delete — only a PoC conversation that
/// shaped no PoC (a shaped one goes with its PoC); every refusal answers 204 like that delete, a running turn 409.
/// </summary>
internal static class PocChatEndpoints
{
    internal sealed record PocChatRequest(string? Message = null, string? Target = null);

    internal static RouteGroupBuilder MapPocChatEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapPost("/pocs/chat", OpenAsync).Needs(Permissions.PocsWrite);
        pocs.MapGet("/pocs/chat", ListOpenAsync).Needs(Permissions.PocsWrite); // 2026-12-10-8f86
        pocs.MapPost("/pocs/{pocId:long}/chat", OpenOfPocAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        pocs.MapGet("/pocs/chat/{dialogId}", ReadAsync).Needs(Permissions.PocsWrite); // 2026-12-07-77d3g
        pocs.MapPost("/pocs/chat/{dialogId}", SendAsync).Needs(Permissions.PocsWrite);
        pocs.MapDelete("/pocs/chat/{dialogId}", DeleteAsync).Needs(Permissions.PocsWrite); // 2026-12-12-7fb3
        return pocs;
    }

    internal static async Task<IResult> ListOpenAsync(ClaimsPrincipal user, PocOpenChats open, CancellationToken cancellationToken) =>
        Results.Ok(await open.ListAsync(user, cancellationToken));

    internal static async Task<IResult> ReadAsync(
        string dialogId, ClaimsPrincipal user, SpecDialogSessionRepository sessions, PocChatAdmission admission, SpecDialogViewReader reader,
        CancellationToken cancellationToken)
    {
        var session = await sessions.GetOpenByThreadAsync(Services.DispatcherDefaults.PlatformDashboard, dialogId, cancellationToken);
        if (session is null || !await admission.MayReadAsync(user, session, cancellationToken)) return Results.NotFound();
        // The installation's projects are not a PoC maker's to see; the workspace opens no other conversation.
        return Results.Ok((await reader.ReadAsync(dialogId, cancellationToken)) with { Projects = [] });
    }

    internal static async Task<IResult> DeleteAsync(
        string dialogId, ClaimsPrincipal user, SpecDialogSessionRepository sessions, SpecDialogOwnership ownership, SpecDialogTurnGate turnGate,
        SpecDialogOperatorInbox inbox, ISpecDialogConversationDeleter deleter, IHeldSandboxRegister holds, CancellationToken cancellationToken)
    {
        var session = await sessions.GetOpenByThreadAsync(Services.DispatcherDefaults.PlatformDashboard, dialogId, cancellationToken);
        if (session is not { Origin: SpecDialogOrigin.Poc, PocId: null }) return Results.NoContent();
        return await SpecDialogDeletionEndpoints.DeleteAsync(
            session.SessionId, user, ownership, turnGate, inbox, deleter, holds, cancellationToken);
    }

    internal static async Task<IResult> SendAsync(string dialogId, PocChatRequest? body, HttpContext ctx, SpecDialogSessionRepository sessions)
    {
        if (string.IsNullOrWhiteSpace(body?.Message)) return Results.BadRequest(new { error = "A message is required." });
        if (MessageSecretRefusal.Of(ctx, body.Message) is { } secret) return secret; // 2026-12-14-666ce
        var session = await sessions.GetOpenByThreadAsync(Services.DispatcherDefaults.PlatformDashboard, dialogId, ctx.RequestAborted);
        var admission = ctx.RequestServices.GetRequiredService<PocChatAdmission>();
        if (session is null || !await admission.MayReadAsync(ctx.User, session, ctx.RequestAborted)) return Results.NotFound();
        return await MessageAsync(ctx, new PocChatAnswer(session.ThreadId, session.SessionId, session.Project, session.PocId), body.Message);
    }

    internal static async Task<IResult> OpenAsync(PocChatRequest? body, HttpContext ctx, PocChatOpening opening)
    {
        if (MessageSecretRefusal.Of(ctx, body?.Message) is { } secret) return secret; // 2026-12-14-666ce: before a conversation opens
        var (answer, refusal) = await opening.OpenNewAsync(ctx.User, body?.Target, ctx.RequestAborted);
        return answer is null ? refusal!.Answer() : await MessageAsync(ctx, answer, body?.Message);
    }

    internal static async Task<IResult> OpenOfPocAsync(long pocId, PocChatRequest? body, HttpContext ctx, PocChatOpening opening)
    {
        if (MessageSecretRefusal.Of(ctx, body?.Message) is { } secret) return secret; // 2026-12-14-666ce
        var (answer, refusal) = await opening.OpenOfPocAsync(ctx.User, pocId, ctx.RequestAborted);
        return answer is null ? refusal!.Answer() : await MessageAsync(ctx, answer, body?.Message);
    }

    private static async Task<IResult> MessageAsync(HttpContext ctx, PocChatAnswer answer, string? message)
    {
        if (string.IsNullOrWhiteSpace(message)) return Results.Ok(answer);
        var session = await ctx.RequestServices.GetRequiredService<SpecDialogSessionRepository>()
            .GetOpenByThreadAsync(Services.DispatcherDefaults.PlatformDashboard, answer.DialogId, ctx.RequestAborted);
        if (session is null) return Results.NotFound();
        if (await ctx.RequestServices.GetRequiredService<PocChatAdmission>().AdmitAsync(ctx.User, session, ctx.RequestAborted) is { } refused)
            return refused;
        SpecDialogEndpoints.Dispatch(ctx, new SpecDialogEndpoints.SpecDialogMessageRequest(answer.DialogId, message, answer.Project),
            SpecDialogOwnership.PrincipalOf(ctx.User), (MayStartRuns: false, MayWriteSecrets: false, ByChatAct: false), DisplayName.Of(ctx.User),
            TurnSurface.Person);
        return Results.Accepted(value: answer);
    }
}
