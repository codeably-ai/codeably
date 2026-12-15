using AgentSmith.Server.A2a;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80b: a stream clock that steps one second per poll instead of waiting, so a stream's keepalive
/// and idle close are counted in polls, never in wall-clock time.</summary>
internal sealed class A2aStepClock : IA2aStreamClock
{
    public long Now { get; private set; }

    public int Polls { get; private set; }

    /// <summary>Runs before each poll returns, with the poll's number — a case cancels the request here.</summary>
    public Action<int>? OnPoll { get; set; }

    public TimeSpan Since(long mark) => TimeSpan.FromSeconds(Now - mark);

    public Task PollAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Now++;
        OnPoll?.Invoke(++Polls);
        ct.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}
