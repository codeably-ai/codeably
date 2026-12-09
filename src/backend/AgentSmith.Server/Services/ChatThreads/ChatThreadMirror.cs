using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatIdentity;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: posts a dialog's lines into the thread linked to it. The first line after the conversation was
/// found under its minted dialog id is preceded by its dashboard address. A person's message from another window is
/// posted with who wrote it and where; the thread's own messages already stand in the thread.
/// 2026-12-07-8c7f: what a person wrote is posted as text the platform shows literally, so it cannot ping a channel or
/// a person; the conversation's own lines keep their links but not their mentions. Only a source chat's own call
/// vouched for keeps a message out of its thread, and an unvouched one naming a chat platform is shown as the dashboard.
/// 2026-12-08-c513b: the model's reply is converted for Slack; the framework's lines are already in chat mrkdwn.
/// 2026-12-08-c513a: a line the conversation says takes the thread's busy sign off — its reply, a notice or a question.
/// </summary>
internal sealed class ChatThreadMirror(
    ChatThreadLinks links, ChatThreadAdapters threads, ChatThreadReplies replies, ChatConversationAddress address,
    ChatLinkReplies names, ILogger<ChatThreadMirror> logger, ChatBusy? busy = null) : IChatThreadMirror
{
    private const string Dashboard = "the dashboard";
    private const string Someone = "Someone";

    public Task TextAsync(string dialogId, string text, CancellationToken ct) =>
        AnswerAsync(dialogId, target => SayAsync(target.Link, text.Defused(target.Link.Platform), ct), ct);

    // 2026-12-08-c513b: converted before defusing, so nothing the conversion makes can mention or broadcast.
    public Task ReplyAsync(string dialogId, string text, CancellationToken ct) =>
        AnswerAsync(dialogId, target => SayAsync(target.Link,
            text.Rendered(target.Link.Platform).Defused(target.Link.Platform), ct), ct);

    public Task SettledAsync(string dialogId, CancellationToken ct) => AnswerAsync(dialogId, _ => Task.CompletedTask, ct);

    private Task SayAsync(ChatThreadLink link, string text, CancellationToken ct) =>
        text.Length > 0 ? PostAsync(link, text, ct) : Task.CompletedTask;

    // What the conversation says answers whoever waited in the thread: the sign comes off even when nothing could be said.
    private Task AnswerAsync(string dialogId, Func<ChatThreadTarget, Task> post, CancellationToken ct) =>
        GuardAsync(dialogId, post, ct, answers: true);

    public Task UserTurnAsync(
        string dialogId, string? author, string? source, bool sourceVouched, string text, CancellationToken ct) =>
        GuardAsync(dialogId, target =>
            sourceVouched && source == new ChatThreadSource(target.Link.Platform, target.Link.ThreadId).Value
                ? Task.CompletedTask
                : PostAsync(target.Link, Elsewhere(target.Link.Platform, author, Where(source, sourceVouched), text), ct), ct);

    /// <summary>Tells a thread whose conversation was just found where it lives on the dashboard.</summary>
    public async Task AnnounceAsync(ChatThreadTarget target, string dialogId, CancellationToken ct)
    {
        if (!target.JustBound || address.For(target.Link.SessionId!, dialogId) is not { } url) return;
        await PostAsync(target.Link, replies.OnTheDashboard(url), ct);
    }

    private async Task GuardAsync(string dialogId, Func<ChatThreadTarget, Task> post, CancellationToken ct, bool answers = false)
    {
        ChatThreadTarget? found = null;
        try
        {
            if (await links.ForDialogAsync(dialogId, ct) is not { } target) return;
            found = target;
            await AnnounceAsync(target, dialogId, ct);
            await post(target);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Dialog {DialogId} could not be mirrored into its chat thread", dialogId);
        }
        finally
        {
            if (answers && found is not null && busy is not null) await busy.ClearAsync(ThreadOf(found.Link), CancellationToken.None);
        }
    }

    /// <summary>The thread a link names, as the thread posters address it.</summary>
    public static ChatThread ThreadOf(ChatThreadLink link) =>
        new(link.Platform, link.ChannelId, link.ThreadId, link.LinkedBy, link.ReplyEndpoint);

    private Task PostAsync(ChatThreadLink link, string text, CancellationToken ct) => threads.PostAsync(ThreadOf(link), text, ct);

    private string Elsewhere(string platform, string? author, string where, string text) =>
        replies.FromElsewhere((author ?? Someone).Inert(platform), where.Inert(platform), text.Inert(platform));

    private string Where(string? source, bool vouched)
    {
        if (string.IsNullOrWhiteSpace(source)) return Dashboard;
        var platform = ChatThreadSource.PlatformOf(source);
        var chat = platform is DispatcherDefaults.PlatformSlack or DispatcherDefaults.PlatformTeams;
        return !vouched && chat ? Dashboard : names.Name(platform);
    }
}
