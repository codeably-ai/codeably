using System.Diagnostics;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: reads the conversation until its turn has answered or the wait is spent; null when it is spent,
/// so the caller is told the turn still runs rather than having its tool call cut by its own client.
/// </summary>
internal sealed class TalkTurnWait
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1); // not a limit: how often the wait looks, not how long

    public async Task<TalkView?> UntilSettledAsync(
        Func<CancellationToken, Task<TalkView>> read, TalkMark? sent, TimeSpan wait, CancellationToken ct)
    {
        var started = Stopwatch.GetTimestamp();
        while (true)
        {
            var view = await read(ct);
            if (view.Settled(sent)) return view;
            var left = wait - Stopwatch.GetElapsedTime(started);
            if (left <= TimeSpan.Zero) return null;
            await Task.Delay(left < Poll ? left : Poll, ct);
        }
    }
}
