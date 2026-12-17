using AgentSmith.Tests.TestHelpers;
using Microsoft.Extensions.Time.Testing;

namespace AgentSmith.Tests.Pocs.Rollout;

/// <summary>2026-12-17-3524b: a manually advanced clock that signals each wait a caller starts on it, so a test knows
/// a follow is between readings before it raises an event or moves the time.</summary>
internal sealed class WaitSignallingClock : FakeTimeProvider
{
    private readonly SemaphoreSlim _waits = new(0);

    public WaitSignallingClock() : base(new DateTimeOffset(2026, 12, 17, 12, 0, 0, TimeSpan.Zero)) { }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = base.CreateTimer(callback, state, dueTime, period);
        if (dueTime > TimeSpan.Zero && dueTime != Timeout.InfiniteTimeSpan) _waits.Release();
        return timer;
    }

    internal Task NextWaitAsync() => _waits.WaitAsync().OrHang("the follow to start its next wait");
}
