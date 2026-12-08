using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Adapters;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackExchange.Redis;

namespace AgentSmith.Tests.Server.SlackEvents;

/// <summary>2026-12-07-dce3c: the first delivery of a Slack event takes it; a Redis failure lets it through.</summary>
public sealed class SlackEventReceiptsTests
{
    [Fact]
    public async Task SlackEventReceipts_TwoInstancesOverOneLock_OneTakesTheEvent()
    {
        var shared = new ClosedTicketFollowUps.InMemoryLock(); // the cross-replica guarantee is RedisClaimLock's SET NX
        var first = new SlackEventReceipts(shared, NullLogger<SlackEventReceipts>.Instance);
        var second = new SlackEventReceipts(shared, NullLogger<SlackEventReceipts>.Instance);

        (await first.FirstAsync("Ev1")).Should().BeTrue();
        (await second.FirstAsync("Ev1")).Should().BeFalse();
        (await second.FirstAsync("Ev2")).Should().BeTrue();
    }

    [Fact]
    public async Task SlackEventReceipts_HoldsTheKeyForAnHourAndNeverReleasesIt()
    {
        var locks = new Mock<IRedisClaimLock>();
        locks.Setup(l => l.TryAcquireAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).ReturnsAsync("t");

        await new SlackEventReceipts(locks.Object, NullLogger<SlackEventReceipts>.Instance).FirstAsync("Ev1");

        locks.Verify(l => l.TryAcquireAsync("agentsmith:chat:slack-event:Ev1", TimeSpan.FromHours(1), It.IsAny<CancellationToken>()));
        locks.Verify(l => l.ReleaseAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    public static TheoryData<Exception> RedisFailures => new()
    {
        new RedisConnectionException(ConnectionFailureType.UnableToConnect, "down"),
        new RedisTimeoutException("slow", CommandStatus.Unknown),
        new TimeoutException("slow"),
    };

    [Theory]
    [MemberData(nameof(RedisFailures))]
    public async Task SlackEventReceipts_RedisFails_LetsTheEventThrough(Exception failure)
    {
        var locks = new Mock<IRedisClaimLock>();
        locks.Setup(l => l.TryAcquireAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).ThrowsAsync(failure);

        (await new SlackEventReceipts(locks.Object, NullLogger<SlackEventReceipts>.Instance).FirstAsync("Ev1")).Should().BeTrue();
    }
}
