using System.Diagnostics;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: the clock a stream polls and measures by — the pause between two reads of the conversation, and
/// how long since a mark, for the keepalive and the idle close. A test steps it instead of waiting.
/// </summary>
internal interface IA2aStreamClock
{
    long Now { get; }

    TimeSpan Since(long mark);

    Task PollAsync(CancellationToken ct);
}

/// <summary>2026-12-15-4d80b: the stream's clock over the monotonic stopwatch, as talk's turn wait measures.</summary>
internal sealed class A2aStreamClock : IA2aStreamClock
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(1); // not a limit: how often a stream looks, not how long

    public long Now => Stopwatch.GetTimestamp();

    public TimeSpan Since(long mark) => Stopwatch.GetElapsedTime(mark);

    public Task PollAsync(CancellationToken ct) => Task.Delay(Poll, ct);
}
