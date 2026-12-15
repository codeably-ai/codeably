using AgentSmith.Server.A2a;
using FluentAssertions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80b: the stream's system clock — monotonic marks, and a poll that ends with the request.</summary>
public sealed class A2aStreamClockTests
{
    private readonly A2aStreamClock _clock = new();

    [Fact]
    public void Since_AMarkTakenNow_IsNeverNegative()
    {
        var mark = _clock.Now;

        _clock.Since(mark).Should().BeGreaterThanOrEqualTo(TimeSpan.Zero);
        _clock.Now.Should().BeGreaterThanOrEqualTo(mark);
    }

    [Fact]
    public async Task Poll_AnAbortedRequest_EndsAtOnce()
    {
        using var aborted = new CancellationTokenSource();
        await aborted.CancelAsync();

        var poll = () => _clock.PollAsync(aborted.Token);

        await poll.Should().ThrowAsync<OperationCanceledException>();
    }
}
