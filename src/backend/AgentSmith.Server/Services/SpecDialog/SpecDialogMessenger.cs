using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// Sends spec-dialog replies threaded via the matching platform adapter's
/// SendInfoAsync (Slack: thread_ts, Teams: thread-scoped conversation id).
/// 2026-12-06-d153b: what a dashboard dialog is sent is mirrored into the chat thread linked to it — a composed line
/// in chat markup, a plain string (the model's reply, a line nothing composed) as it stands.
/// </summary>
public sealed class SpecDialogMessenger(
    IEnumerable<IPlatformAdapter> adapters,
    ILogger<SpecDialogMessenger> logger,
    IChatThreadMirror? mirror = null)
{
    private const string ReplyTitle = "Spec dialog";

    private readonly Dictionary<string, IPlatformAdapter> _adapters =
        adapters.ToDictionary(a => a.Platform, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 2026-09-15-cb3e: a line the framework composed, bound to the dialect this platform's
    /// channel reads. The overload below sends a string as it stands — which is how the
    /// design master's own reply reaches a reader unrewritten.
    /// </summary>
    public async Task SendAsync(
        string platform, string channelId, string threadId, ComposedReply reply,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reply);
        await DeliverAsync(platform, channelId, threadId, reply.In(SpecDialogMarkup.For(platform)), cancellationToken);
        await MirrorAsync(channelId, threadId, reply.In(SpecDialogMarkup.ChatMrkdwn), cancellationToken);
    }

    public async Task SendAsync(
        string platform, string channelId, string threadId, string text,
        CancellationToken cancellationToken)
    {
        await DeliverAsync(platform, channelId, threadId, text, cancellationToken);
        await MirrorAsync(channelId, threadId, text, cancellationToken);
    }

    /// <summary>
    /// 2026-12-08-c513b: the design master's own reply, written in CommonMark. Marked as the model's here, where that is
    /// known, so Slack can be given mrkdwn without rewriting the lines the framework composed.
    /// </summary>
    public async Task SendReplyAsync(
        string platform, string channelId, string threadId, string text, CancellationToken cancellationToken)
    {
        await DeliverAsync(platform, channelId, threadId, text.Rendered(platform).Defused(platform), cancellationToken);
        if (mirror is null) return;
        if (text.Length > 0) await mirror.ReplyAsync(DialogOf(channelId, threadId), text, cancellationToken);
        else await mirror.SettledAsync(DialogOf(channelId, threadId), cancellationToken);
    }

    /// <summary>2026-12-08-c513a: a turn ended with nothing sent (cancelled); a chat thread showing the dialog stops
    /// showing that it waits.</summary>
    public Task SettledAsync(string channelId, string threadId, CancellationToken cancellationToken) =>
        mirror?.SettledAsync(DialogOf(channelId, threadId), cancellationToken) ?? Task.CompletedTask;

    // The dialog id is the thread; a session with none is addressed by its channel (DialogTarget's rule).
    private Task MirrorAsync(string channelId, string threadId, string text, CancellationToken ct) =>
        mirror is not null && text.Length > 0 ? mirror.TextAsync(DialogOf(channelId, threadId), text, ct) : Task.CompletedTask;

    private static string DialogOf(string channelId, string threadId) => string.IsNullOrEmpty(threadId) ? channelId : threadId;

    private async Task DeliverAsync(
        string platform, string channelId, string threadId, string text, CancellationToken cancellationToken)
    {
        if (!_adapters.TryGetValue(platform, out var adapter))
        {
            logger.LogWarning(
                "No platform adapter for '{Platform}' — spec-dialog reply dropped", platform);
            return;
        }
        await adapter.SendInfoAsync(channelId, ReplyTitle, text, threadId, cancellationToken);
    }

    /// <summary>
    /// 2026-12-07-77d3d: a question with choices — <paramref name="line"/>, the agent's own sentence, goes to the dialog
    /// with the typed question under it; the chat thread linked to it reads <paramref name="chatText"/>, the whole
    /// question as text, because a thread answers in words.
    /// </summary>
    public async Task<DialogAnswer?> AskQuestionAsync(
        string platform, string channelId, string threadId, string line, DialogQuestion question,
        ComposedReply chatText, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chatText);
        await DeliverAsync(platform, channelId, threadId, line, cancellationToken);
        await MirrorAsync(channelId, threadId, chatText.In(SpecDialogMarkup.ChatMrkdwn), cancellationToken);
        return await AskQuestionAsync(platform, channelId, threadId, question, cancellationToken);
    }

    /// <summary>
    /// p0315c: posts a typed question threaded via the platform's generic
    /// question blocks/cards (Slack Block Kit approve/reject buttons, Teams
    /// Adaptive Card actions — the p0058 surface) and waits for the button
    /// answer. Returns null on timeout, cancellation, or when the platform
    /// has no adapter — text replies in the thread stay the fallback path.
    /// </summary>
    public async Task<DialogAnswer?> AskQuestionAsync(
        string platform, string channelId, string threadId, DialogQuestion question,
        CancellationToken cancellationToken)
    {
        if (!_adapters.TryGetValue(platform, out var adapter))
        {
            logger.LogWarning(
                "No platform adapter for '{Platform}' — spec-dialog question buttons unavailable, "
                + "text replies in the thread still work", platform);
            return null;
        }
        return await adapter.AskTypedQuestionAsync(channelId, question, threadId, cancellationToken);
    }
}
