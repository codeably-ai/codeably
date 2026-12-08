using System.Security.Claims;
using AgentSmith.Contracts.Dialogue;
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
/// </summary>
internal static class PocChatEndpoints
{
    internal sealed record PocChatRequest(string? Message = null, string? Target = null);

    internal static RouteGroupBuilder MapPocChatEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapPost("/pocs/chat", OpenAsync).Needs(Permissions.PocsWrite);
        pocs.MapPost("/pocs/{pocId:long}/chat", OpenOfPocAsync).Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> OpenAsync(PocChatRequest? body, HttpContext ctx, PocChatOpening opening)
    {
        var (answer, refusal) = await opening.OpenNewAsync(ctx.User, body?.Target, ctx.RequestAborted);
        return answer is null ? refusal!.Answer() : await MessageAsync(ctx, answer, body?.Message);
    }

    internal static async Task<IResult> OpenOfPocAsync(long pocId, PocChatRequest? body, HttpContext ctx, PocChatOpening opening)
    {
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
            SpecDialogOwnership.PrincipalOf(ctx.User), mayStartRuns: false, mayWriteSecrets: false, DisplayName.Of(ctx.User), TurnSurface.Person);
        return Results.Accepted(value: answer);
    }
}
