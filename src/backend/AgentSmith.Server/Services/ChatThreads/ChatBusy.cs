using System.Collections.Concurrent;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-08-c513a: the sign that a turn runs for a chat message — Slack's hourglass reaction on it, Teams' typing —
/// from the moment the message is taken until something answers in its thread. The mark is kept in
/// <see cref="IChatBusyMarks"/> by thread, because the answer may be posted by another replica; a platform whose sign
/// fades is shown again, by one loop per thread, while the mark stands. Cosmetic: it never fails or holds up a turn —
/// only the caller's own cancellation leaves it — and a sign that could not be remembered is not shown, since nothing
/// could take it back.
/// </summary>
public sealed class ChatBusy(
    IChatBusyMarks marks, ChatThreadAdapters threads, TimeProvider clock, ILogger<ChatBusy> logger) : IDisposable
{
    internal const string KeyPrefix = "agentsmith:chat:busy:";

    private const string NoId = "-";

    // How long the waiting messages are kept for the answer that takes their sign off.
    internal static readonly TimeSpan Kept = TimeSpan.FromHours(24); // not a limit: no turn is cut, only a forgotten mark
    // How long a fading sign is shown again without an answer: a turn's replica that died stops nobody's typing.
    internal static readonly TimeSpan Fading = TimeSpan.FromMinutes(10); // not a limit: the turn runs on, unsigned
    // How long showing the sign may hold up the turn it belongs to.
    internal static readonly TimeSpan ShowWait = TimeSpan.FromSeconds(5); // not a limit: the turn runs on, unsigned

    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentDictionary<string, byte> _repeating = new();

    /// <summary>Shows that a turn runs for <paramref name="messageId"/> in <paramref name="thread"/>.</summary>
    public async Task MarkAsync(ChatThread thread, string? messageId, CancellationToken ct)
    {
        var key = KeyOf(thread);
        try
        {
            await marks.AddAsync(key, messageId ?? NoId, Kept, ct);
            using var bounded = new CancellationTokenSource(ShowWait, clock);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, bounded.Token, _stopping.Token);
            if (await threads.ShowBusyAsync(thread, messageId, linked.Token) is { } repeat && _repeating.TryAdd(key, 0))
                _ = RepeatAsync(thread, messageId, key, repeat);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogDebug(ex, "The busy sign could not be shown in {Platform} thread {Thread}", thread.Platform, thread.ThreadId);
        }
    }

    /// <summary>Takes the sign off every message of <paramref name="thread"/> that waited.</summary>
    public async Task ClearAsync(ChatThread thread, CancellationToken ct)
    {
        try
        {
            foreach (var messageId in await marks.TakeAsync(KeyOf(thread), ct))
                await threads.ClearBusyAsync(thread, messageId == NoId ? null : messageId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogDebug(ex, "The busy sign could not be cleared in {Platform} thread {Thread}", thread.Platform, thread.ThreadId);
        }
    }

    // Shows the fading sign again while the mark stands, for at most Fading; shutting down ends it too.
    private async Task RepeatAsync(ChatThread thread, string? messageId, string key, TimeSpan every)
    {
        var until = clock.GetUtcNow() + Fading;
        try
        {
            while (clock.GetUtcNow() < until)
            {
                await Task.Delay(every, clock, _stopping.Token);
                if (!await marks.StandsAsync(key, _stopping.Token)) return;
                await threads.ShowBusyAsync(thread, messageId, _stopping.Token);
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "The busy sign stopped repeating in {Platform} thread {Thread}", thread.Platform, thread.ThreadId);
        }
        finally
        {
            _repeating.TryRemove(key, out _);
        }
    }

    /// <summary>How many threads this instance shows a fading sign again for.</summary>
    internal int Repeating => _repeating.Count;

    internal static string KeyOf(ChatThread thread) =>
        $"{KeyPrefix}{thread.Platform}:{thread.ChannelId}:{thread.ThreadId ?? thread.ChannelId}";

    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
    }
}
