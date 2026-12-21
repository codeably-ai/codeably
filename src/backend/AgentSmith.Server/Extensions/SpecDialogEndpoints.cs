using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Events;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-09-15-9033: the dashboard channel's ingestion route — one message in, routed
/// through the same spec-dialog router Slack and Teams reach. The signed-in principal is
/// the session's owner, and a message for a dialog owned by someone else is refused here
/// rather than served an empty transcript.
/// </summary>
internal static class SpecDialogEndpoints
{
    private const string ChatSource = "chat:dashboard";

    internal static WebApplication MapSpecDialogEndpoints(this WebApplication app)
    {
        app.MapPost("/api/spec-dialog/messages", (Delegate)IngestAsync)
           .Needs(Security.Permissions.DialogWrite).InProject(Security.ProjectFrom.Body);
        return app;
    }

    /// <summary>One message from a browser: the dialog id the page minted, the text, and —
    /// 2026-09-20-4b0aa — the project the page holds, so a FIRST message can open its own
    /// conversation. A caller that names none is answered exactly as it always was.</summary>
    /// <param name="ProposalId">2026-11-10-ccd9: the card the message was sent from, so an approve or reject decides that card.</param>
    /// <param name="Source">2026-12-06-d153b: where the message is written from — a chat thread, or what an outside
    /// agent calls itself; shown beside the message in the conversation's other windows.</param>
    internal sealed record SpecDialogMessageRequest(
        string DialogId, string Text, string? Project = null, string? TicketId = null, string? ProposalId = null, string? Source = null);

    internal static async Task<IResult> IngestAsync(SpecDialogMessageRequest body, HttpContext ctx)
    {
        if (string.IsNullOrWhiteSpace(body.DialogId) || string.IsNullOrWhiteSpace(body.Text)) return Results.BadRequest("dialogId and text are required");
        if (Security.MessageSecretRefusal.Of(ctx, body.Text) is { } secret) return secret; // 2026-12-14-666ce: before anything holds it

        // 2026-10-15-4a4db: a conversation of a project the caller holds no dialog.write in does not exist for them.
        var admission = await ctx.RequestServices.GetRequiredService<Security.DialogMessageScope>()
            .AdmitAsync(ctx.User, body.DialogId, body.Project, body.Text, ctx.RequestAborted);
        if (admission.Refusal is { } refusal) return Results.Json(new { error = refusal }, statusCode: StatusCodes.Status403Forbidden);
        if (!admission.Admitted) return Results.NotFound();
        if (ctx.RequestServices.GetService<Services.Pocs.Chat.PocChatAdmission>() is { } pocChat // 2026-12-07-77d3f: makers, one at a time
            && await pocChat.AdmitAsync(ctx.User, body.DialogId, ctx.RequestAborted) is { } poc) return poc;
        var surface = ctx.RequestServices.GetRequiredService<Security.AgentSurfaceNonce>() // 9801a: only talk presents the nonce
            .SurfaceOf(ctx.Request.Headers[Security.AgentSurfaceNonce.Header].ToString());
        var ownership = ctx.RequestServices.GetRequiredService<SpecDialogOwnership>();
        var owner = ownership.OwnerOf(ctx.User);
        if (!await ownership.MayWatchAsync(body.DialogId, ctx.User, ctx.RequestAborted))
        {
            await EmitChatAsync(ctx, body.DialogId, actioned: false, skipReason: "not-the-owner");
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        if (ctx.RequestServices.GetService<DialogWriterAdmission>() is { } writers // 2026-12-11-470db: one surface writes at a time
            && await writers.AdmitAsync(body.DialogId, surface, ctx.RequestAborted) is { } led) return led;
        await EmitChatAsync(ctx, body.DialogId, actioned: true, skipReason: null);
        var mayWriteSecrets = ctx.RequestServices.GetRequiredService<Security.DialogMessageScope>().MayWriteSecrets(ctx.User);
        // 2026-12-07-8c7f: only chat's own call vouches for a source; the policy scheme sent this bearer to its handler.
        var byChatAct = Security.PresentedCredential.Read(ctx) is { IsChatAct: true };
        Dispatch(ctx, body, owner, (admission.MayStartRuns, mayWriteSecrets, byChatAct), Security.DisplayName.Of(ctx.User), surface);
        return Results.Accepted();
    }

    /// <summary>
    /// Fire-and-forget on a FRESH scope, the way both chat channels dispatch. A design
    /// turn runs a master: awaiting it here would hold the connection for the whole turn, and
    /// passing the request's token would abort the conversation the moment the tab closed.
    /// <para>2026-09-22-476a: the scope is ASYNC — the turn resolves the transient, async-only
    /// sandbox coordinator, and a synchronous Dispose throws after the reply is written.</para>
    /// </summary>
    internal static void Dispatch(
        HttpContext ctx, SpecDialogMessageRequest body, string owner,
        (bool MayStartRuns, bool MayWriteSecrets, bool ByChatAct) holds, string? author, TurnSurface surface)
    {
        var (dialogId, text) = (body.DialogId, body.Text.Trim());
        var scopeFactory = ctx.RequestServices.GetRequiredService<IServiceScopeFactory>();
        var connections = ctx.RequestServices.GetService<Services.Connections.IConnectionGrants>()?.Of(ctx.User); // 7534b: unset holds none
        var logger = ctx.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("AgentSmith.Server.SpecDialogIngestion");
        // 2026-09-28-1da5b: the handle goes to whatever wants to watch work nobody awaits.
        var work = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                // 2026-11-18-78efa: what the poster holds beyond the dialog, for an Apply this message decides.
                scope.ServiceProvider.GetRequiredService<DialogDeciderGrants>().Hold(holds.MayWriteSecrets, holds.ByChatAct, connections);
                await scope.ServiceProvider.GetRequiredService<DashboardDialogDispatcher>()
                    .DispatchAsync(dialogId, text, owner, holds.MayStartRuns, body.Project, CancellationToken.None,
                        body.TicketId, author, body.ProposalId, surface, source: body.Source, claimsWriter: true);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Fire-and-forget spec-dialog dispatch failed");
            }
        });
        ctx.RequestServices.GetService<Services.SpecDialog.IDispatchedWork>()?.Started(work);
    }

    // p0173c: chat-channel ingestion is a SystemEvent. Metadata only — no message text in the
    // payload, the security boundary both other channels hold to.
    private static async Task EmitChatAsync(
        HttpContext ctx, string dialogId, bool actioned, string? skipReason)
    {
        var publisher = ctx.RequestServices.GetService<ISystemEventPublisher>();
        if (publisher is null) return;
        try
        {
            await publisher.PublishAsync(new ChatMessageReceivedEvent(
                Source: ChatSource, Channel: dialogId, MessageType: "message",
                Actioned: actioned, SkipReason: skipReason, Timestamp: DateTimeOffset.UtcNow));
        }
        catch (Exception ex)
        {
            // fire-and-warn — never break the HTTP response on a publish failure
            ctx.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("AgentSmith.Server.SpecDialogIngestion")
                .LogWarning(ex, "The spec-dialog ingestion event could not be published");
        }
    }
}
