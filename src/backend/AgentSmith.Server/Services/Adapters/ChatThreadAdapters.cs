using AgentSmith.Contracts.Dialogue;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// The thread posters by platform. A chat run is answered on the platform its thread is on —
/// the platform the binding recorded, never whichever adapter a single resolve happens to yield.
/// A thread on a platform this server has no poster for is logged, not thrown: the run goes on
/// either way, and the dashboard still shows it.
/// </summary>
public sealed class ChatThreadAdapters(
    IEnumerable<IChatThreadAdapter> adapters, ILogger<ChatThreadAdapters> logger)
{
    public string? ReplyEndpointFor(string platform, string channelId) =>
        Find(platform)?.ReplyEndpointFor(channelId);

    public async Task PostAsync(ChatThread thread, string text, CancellationToken cancellationToken)
    {
        if (Resolve(thread) is { } adapter) await adapter.PostAsync(thread, text, cancellationToken);
    }

    public async Task PostQuestionAsync(ChatThread thread, DialogQuestion question, CancellationToken cancellationToken) =>
        await TryPostQuestionAsync(thread, question, cancellationToken);

    /// <summary>2026-11-10-ccd9: the same post, saying what was posted — null when no poster took it, a card nobody posted
    /// is not one a thread was shown. 2026-11-11-205fh: with the platform's own id and time.</summary>
    public async Task<PostedMessage?> TryPostQuestionAsync(ChatThread thread, DialogQuestion question, CancellationToken cancellationToken) =>
        Resolve(thread) is { } adapter ? await adapter.PostQuestionAsync(thread, question, cancellationToken) : null;

    /// <summary>2026-12-06-d153b: clears a posted question's buttons on the thread's platform.</summary>
    public async Task ClearQuestionAsync(
        ChatThread thread, string messageId, string questionText, string outcome, CancellationToken cancellationToken)
    {
        if (Resolve(thread) is { } adapter)
            await adapter.ClearQuestionAsync(thread, messageId, questionText, outcome, cancellationToken);
    }

    /// <summary>2026-12-07-dce3b: a private post on the thread's platform; false when no poster took it.</summary>
    public async Task<bool> PostPrivatelyAsync(
        ChatThread thread, ChatPrivateAddress to, string text, string pointer, CancellationToken cancellationToken) =>
        Resolve(thread) is { } adapter && await adapter.PostPrivatelyAsync(thread, to, text, pointer, cancellationToken);

    /// <summary>2026-12-08-c513a: the busy sign on the thread's platform; how often it must be shown again, or null.</summary>
    public async Task<TimeSpan?> ShowBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken)
    {
        if (Find(thread.Platform) is not { } adapter) return null;
        await adapter.ShowBusyAsync(thread, messageId, cancellationToken);
        return adapter.BusyRepeat;
    }

    /// <summary>2026-12-08-c513a: takes the busy sign off <paramref name="messageId"/>.</summary>
    public async Task ClearBusyAsync(ChatThread thread, string? messageId, CancellationToken cancellationToken)
    {
        if (Find(thread.Platform) is { } adapter) await adapter.ClearBusyAsync(thread, messageId, cancellationToken);
    }

    private IChatThreadAdapter? Resolve(ChatThread thread)
    {
        var adapter = Find(thread.Platform);
        if (adapter is null)
            logger.LogWarning(
                "No chat thread adapter for '{Platform}' — nothing posted to {Channel}",
                thread.Platform, thread.ChannelId);
        return adapter;
    }

    private IChatThreadAdapter? Find(string platform) =>
        adapters.FirstOrDefault(a => string.Equals(a.Platform, platform, StringComparison.OrdinalIgnoreCase));
}
