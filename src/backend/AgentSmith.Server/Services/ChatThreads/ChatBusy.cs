using AgentSmith.Server.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Adapters;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>
/// 2026-12-08-c513a: the sign that a turn runs for a chat message — Slack's hourglass reaction on it, Teams' typing —
/// from the moment the message is taken until something answers in its thread. The mark is kept in
/// <see cref="IChatBusyMarks"/> by thread, because the answer may be posted by another replica; a platform whose sign
/// fades is shown again while the mark stands. Cosmetic: nothing here throws, and a sign that could not be remembered
/// is not shown, since nothing could take it back.
/// </summary>
public sealed class ChatBusy(
    IChatBusyMarks marks, ChatThreadAdapters threads, TimeProvider clock, ILogger<ChatBusy> logger)
{
    internal const string KeyPrefix = "agentsmith:chat:busy:";

    private const string NoId = "-";

    // How long a mark nothing took (its replica died mid-turn) outlives its turn.
    internal static readonly TimeSpan Lapse = TimeSpan.FromMinutes(10); // not a limit: it ends no work, only a stale mark

    /// <summary>Shows that a turn runs for <paramref name="messageId"/> in <paramref name="thread"/>.</summary>
    public async Task MarkAsync(ChatThread thread, string? messageId, CancellationToken ct)
    {
        var key = KeyOf(thread);
        try
        {
            await marks.AddAsync(key, messageId ?? NoId, Lapse, ct);
            if (await threads.ShowBusyAsync(thread, messageId, ct) is { } repeat)
                _ = RepeatAsync(thread, messageId, key, repeat);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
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
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "The busy sign could not be cleared in {Platform} thread {Thread}", thread.Platform, thread.ThreadId);
        }
    }

    // Shows the fading sign again while the mark stands; the mark lapsing ends it as surely as clearing does.
    private async Task RepeatAsync(ChatThread thread, string? messageId, string key, TimeSpan every)
    {
        try
        {
            while (true)
            {
                await Task.Delay(every, clock);
                if (!await marks.StandsAsync(key, CancellationToken.None)) return;
                await threads.ShowBusyAsync(thread, messageId, CancellationToken.None);
            }
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "The busy sign stopped repeating in {Platform} thread {Thread}", thread.Platform, thread.ThreadId);
        }
    }

    internal static string KeyOf(ChatThread thread) =>
        $"{KeyPrefix}{thread.Platform}:{thread.ChannelId}:{thread.ThreadId ?? thread.ChannelId}";
}
