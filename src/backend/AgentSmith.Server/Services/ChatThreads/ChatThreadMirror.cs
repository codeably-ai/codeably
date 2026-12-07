using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Server.Services.ChatIdentity;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-06-d153b: posts a dialog's lines into the thread linked to it. The first line after the conversation was
/// found under its minted dialog id is preceded by its dashboard address. A person's message from another window is
/// posted with who wrote it and where; the thread's own messages already stand in the thread.
/// </summary>
internal sealed class ChatThreadMirror(
    ChatThreadLinks links, ChatThreadAdapters threads, ChatThreadReplies replies, ChatConversationAddress address,
    ChatLinkReplies names, ILogger<ChatThreadMirror> logger) : IChatThreadMirror
{
    private const string Dashboard = "the dashboard";
    private const string Someone = "Someone";

    public Task TextAsync(string dialogId, string text, CancellationToken ct) =>
        GuardAsync(dialogId, target => PostAsync(target.Link, text, ct), ct);

    public Task UserTurnAsync(string dialogId, string? author, string? origin, string text, CancellationToken ct) =>
        GuardAsync(dialogId, target =>
            origin == new ChatThreadOrigin(target.Link.Platform, target.Link.ThreadId).Value
                ? Task.CompletedTask
                : PostAsync(target.Link, replies.FromElsewhere(author ?? Someone, Where(origin), text), ct), ct);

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

    private string Where(string? origin) =>
        string.IsNullOrWhiteSpace(origin) ? Dashboard : names.Name(ChatThreadOrigin.PlatformOf(origin));
}
