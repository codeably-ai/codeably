using AgentSmith.Contracts.Dialogue;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-09-15-9033: one message from the dashboard channel, routed. The spec-dialog
/// router answers a /spec command and every message inside an open session; anything else
/// it hands back for the intent path, and a dedicated dialog page has no other
/// conversation to fall through to — so an unroutable message is ANSWERED here rather
/// than dropped the way a chat-channel aside is.
/// </summary>
public sealed class DashboardDialogDispatcher(
    SpecDialogRouter router,
    DashboardDialogOpening opening,
    SpecDialogMessenger messenger,
    SpecDialogSessionManager sessions,
    SpecDialogNotices notices,
    ILogger<DashboardDialogDispatcher> logger,
    DialogWriterClaims? writers = null) // 2026-12-11-470db
{
    private const string Platform = DispatcherDefaults.PlatformDashboard;

    // 2026-09-17-042ek: a plain string, never a ComposedReply, because this path exists only
    // on the dashboard — so it is worded for the page directly. The page's affordances are the
    // New conversation button, the control labelled Project above it, and the conversation
    // list in the left column, which holds closed conversations as well as open ones.
    // 2026-12-06-d153b: composed after all, because a chat thread showing this dialog reads the chat wording.
    private static readonly ComposedReply NoOpenDialog = new(m => m.Wording(
        "No conversation is open here. Start one with /spec in a new thread.",
        "No spec dialog is open here. Start one with the New conversation button — pick a "
        + "project first when several are configured. Your conversations are listed on the left."));

    /// <summary>2026-09-17-042eg: <paramref name="mayStartRuns"/> is whether the signed-in
    /// principal holds runs.control — the permission that moves a filed ticket into a trigger
    /// status, which is the one thing approving here does beyond filing.
    /// <para>
    /// 2026-09-20-4b0aa: <paramref name="project"/> is the project the page holds, and it is what
    /// lets the FIRST message open its own conversation. The page used to post an opening command
    /// and then the message; the route answers before either has run, so the two were independent
    /// background tasks with no ordering — and when the message won, it found no open session and
    /// was answered with the tutorial instead of being stored. Both acts now happen here, in one
    /// task, in order.
    /// </para></summary>
    /// <param name="ticketId">2026-09-25-8e51b: the ticket the page was opened on, when it was.
    /// It rides with the project: a FIRST message is what opens the conversation, and one that missed its
    /// binding can never be given one.</param><param name="author">The poster's display name, kept on the turn.</param>
    /// <param name="proposalId">2026-11-10-ccd9: the card the message was sent from — the id of the proposal the
    /// page showed — so an approve or reject decides exactly that card.</param>
    /// <param name="surface">2026-12-06-9801a: Agent only for a message the MCP talk endpoint sent.</param>
    /// <param name="origin">2026-12-07-0861: who opens the conversation when this message is the one that opens it.</param>
    /// <param name="source">2026-12-06-d153b: where this message was written from — a chat thread, or what an outside
    /// caller names — kept on its turn. Not <paramref name="origin"/>: that is who opened the conversation.</param>
    /// <param name="claimsWriter">2026-12-11-470db: the message claims the conversation for its surface once open — set by
    /// the messages route, whose admission could not claim a conversation its first message had not opened yet.</param>
    public async Task DispatchAsync(
        string dialogId, string text, string userId, bool mayStartRuns,
        string? project, CancellationToken cancellationToken, string? ticketId = null, string? author = null,
        string? proposalId = null, TurnSurface surface = TurnSurface.Person,
        string origin = SpecDialogOrigin.Person, string? source = null, bool claimsWriter = false)
    {
        try
        {
            var opened = await opening.OpenedAsync(dialogId, project, userId, cancellationToken, ticketId, origin);
            if (opened.Say is { } say) await TellAsync(dialogId, say, cancellationToken); // 2026-12-08-db59
            if (!opened.Proceed) return;
            if (claimsWriter && writers is not null && await sessions.GetOpenByThreadAsync(Platform, dialogId, cancellationToken) is
                { IsPocChat: false } state) await writers.ClaimAsync(state.JobId, surface, cancellationToken);
            // The dialog id is both channel and thread: a browser page holds exactly one
            // conversation and has no channel above it to group them by.
            if (await router.TryRouteAsync(
                    text, userId, dialogId, dialogId, Platform, mayStartRuns, cancellationToken, author, proposalId,
                    surface: surface, source: source))
                return;
            await TellAsync(dialogId, NoOpenDialog, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "The spec dialog {DialogId} could not continue", dialogId);
            await TellOpenAsync(dialogId, $"The spec dialog could not continue: {ex.Message}");
        }
    }

    // 2026-12-07-b471b: an open conversation keeps the line as a Notice turn as well, so a reader of it — talk, a reload —
    // sees why the message got no answer. The cause is often the store itself: a read or keep that fails falls back to
    // the push alone, as before.
    private async Task TellOpenAsync(string dialogId, string text)
    {
        try
        {
            if (await sessions.GetOpenByThreadAsync(Platform, dialogId, CancellationToken.None) is { } state)
            {
                await notices.SayAsync(state, text, CancellationToken.None);
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The spec dialog {DialogId} could not keep what happened; it is pushed alone", dialogId);
        }
        await TellAsync(dialogId, new ComposedReply(_ => text), CancellationToken.None);
    }

    // The page is the only place this conversation exists, so failing to reach it leaves
    // a person waiting on a reply that will never arrive — worth a warning of its own.
    private async Task TellAsync(string dialogId, ComposedReply text, CancellationToken cancellationToken)
    {
        try
        {
            await messenger.SendAsync(Platform, dialogId, dialogId, text, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "The spec dialog {DialogId} could not be told what happened", dialogId);
        }
    }
}
