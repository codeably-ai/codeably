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
/// a person; the conversation's own lines keep their links but not their mentions. Only an origin chat's own call
/// vouched for keeps a message out of its thread, and an unvouched one naming a chat platform is shown as the dashboard.
/// </summary>
internal sealed class ChatThreadMirror(
    ChatThreadLinks links, ChatThreadAdapters threads, ChatThreadReplies replies, ChatConversationAddress address,
    ChatLinkReplies names, ILogger<ChatThreadMirror> logger) : IChatThreadMirror
{
    private const string Dashboard = "the dashboard";
    private const string Someone = "Someone";

    public Task TextAsync(string dialogId, string text, CancellationToken ct) =>
        GuardAsync(dialogId, target => PostAsync(target.Link, text.Defused(target.Link.Platform), ct), ct);

    public Task UserTurnAsync(
        string dialogId, string? author, string? origin, bool originVouched, string text, CancellationToken ct) =>
        GuardAsync(dialogId, target =>
            originVouched && origin == new ChatThreadOrigin(target.Link.Platform, target.Link.ThreadId).Value
                ? Task.CompletedTask
                : PostAsync(target.Link, Elsewhere(target.Link.Platform, author, Where(origin, originVouched), text), ct), ct);

    /// <summary>Tells a thread whose conversation was just found where it lives on the dashboard.</summary>
    public async Task AnnounceAsync(ChatThreadTarget target, string dialogId, CancellationToken ct)
    {
        if (!target.JustBound || address.For(target.Link.SessionId!, dialogId) is not { } url) return;
        await PostAsync(target.Link, replies.OnTheDashboard(url), ct);
    }

    private async Task GuardAsync(string dialogId, Func<ChatThreadTarget, Task> post, CancellationToken ct)
    {
        try
        {
            if (await links.ForDialogAsync(dialogId, ct) is not { } target) return;
            await AnnounceAsync(target, dialogId, ct);
            await post(target);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Dialog {DialogId} could not be mirrored into its chat thread", dialogId);
        }
    }

    /// <summary>The thread a link names, as the thread posters address it.</summary>
    public static ChatThread ThreadOf(ChatThreadLink link) =>
        new(link.Platform, link.ChannelId, link.ThreadId, link.LinkedBy, link.ReplyEndpoint);

    private Task PostAsync(ChatThreadLink link, string text, CancellationToken ct) => threads.PostAsync(ThreadOf(link), text, ct);

    private string Elsewhere(string platform, string? author, string where, string text) =>
        replies.FromElsewhere((author ?? Someone).Inert(platform), where.Inert(platform), text.Inert(platform));

    private string Where(string? origin, bool vouched)
    {
        if (string.IsNullOrWhiteSpace(origin)) return Dashboard;
        var platform = ChatThreadOrigin.PlatformOf(origin);
        var chat = platform is DispatcherDefaults.PlatformSlack or DispatcherDefaults.PlatformTeams;
        return !vouched && chat ? Dashboard : names.Name(platform);
    }
}
