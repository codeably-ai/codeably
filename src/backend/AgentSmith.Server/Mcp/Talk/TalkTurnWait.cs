using System.Diagnostics;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: reads the conversation until its turn has answered or the wait is spent, so the caller is told
/// rather than having its tool call cut by its own client. 2026-12-07-b471b: it returns the last read either way, for the
/// caller to tell a conversation that never opened from a turn that still runs.
/// </summary>
internal sealed class TalkTurnWait
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1); // not a limit: how often the wait looks, not how long

    public Task<TalkView> UntilSettledAsync(
        Func<CancellationToken, Task<TalkView>> read, TalkMark? sent, TimeSpan wait, CancellationToken ct) =>
        UntilAsync(read, view => view.Settled(sent), wait, ct);

    /// <summary>2026-12-15-4d80a: reads until <paramref name="done"/> holds or the wait is spent — A2A waits for a new
    /// conversation to open, then for it to settle, within one budget.</summary>
    public async Task<TalkView> UntilAsync(
        Func<CancellationToken, Task<TalkView>> read, Func<TalkView, bool> done, TimeSpan wait, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            var view = await read(ct);
            if (done(view)) return view;
            var left = wait - Stopwatch.GetElapsedTime(started);
            if (left <= TimeSpan.Zero) return view;
            await Task.Delay(left < Poll ? left : Poll, ct);
        }
    }
}
