using AgentSmith.Sandbox.Agent.Services;
using AgentSmith.Sandbox.Wire;
using AgentSmith.Tests.TestHelpers;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using StackExchange.Redis;

namespace AgentSmith.Sandbox.Agent.Tests.Services;

/// <summary>
/// 2026-12-11-f9c6b: a publish wakes the waiter without its fallback interval passing; the signal is latched, so a
/// publish before the wait is not lost; the per-job user may wake only its own job; without pub/sub the wake only
/// times out, which is today's polling. Each wake's fallback is <see cref="TestWaits.Hang"/>: a wait that ends at all
/// ended on the publish.
/// </summary>
[Collection(nameof(RedisJobBusCollection))]
[Trait("Category", "NeedsDocker")]
public sealed class RedisWakeTests(RedisJobBusFixture fixture)
{
    [Fact]
    public async Task Wake_PublishAfterTheWaitStarted_EndsTheWait()
    {
        await using var redis = await ConnectionMultiplexer.ConnectAsync(fixture.ConnectionString);
        var channel = RedisKeys.ResultPushedChannel($"job{Guid.NewGuid():N}");
        await using var wake = await RedisWake.SubscribeAsync(redis, channel, NullLogger.Instance);

        var waiting = wake.WaitAsync(TestWaits.Hang, CancellationToken.None);
        RedisWake.Publish(redis, channel);

        (await waiting.OrHang("the publish to wake the waiter")).Should().BeTrue("the publish ended it, not the fallback");
        wake.Subscribed.Should().BeTrue();
    }

    [Fact]
    public async Task Wake_PublishBeforeTheWait_IsLatched()
    {
        await using var redis = await ConnectionMultiplexer.ConnectAsync(fixture.ConnectionString);
        var channel = RedisKeys.StepPushedChannel($"job{Guid.NewGuid():N}");
        await using var wake = await RedisWake.SubscribeAsync(redis, channel, NullLogger.Instance);
        await using var probe = await RedisWake.SubscribeAsync(redis, channel, NullLogger.Instance);

        RedisWake.Publish(redis, channel);
        (await probe.WaitAsync(TestWaits.Hang, CancellationToken.None).OrHang("the publish to arrive")).Should().BeTrue();

        (await wake.WaitAsync(TestWaits.Hang, CancellationToken.None).OrHang("the latched signal"))
            .Should().BeTrue("a publish that arrived between an empty pop and the wait is kept");
    }

    [Fact]
    public async Task Wake_PerJobUser_WakesOnItsOwnJobAndIsRefusedAnother()
    {
        var jobId = $"job{Guid.NewGuid():N}";
        await using var admin = await ConnectionMultiplexer.ConnectAsync(fixture.ConnectionString);
        await using var agent = await ConnectAsJobUser(admin, jobId);

        await using var own = await RedisWake.SubscribeAsync(agent, RedisKeys.StepPushedChannel(jobId), NullLogger.Instance);
        await using var foreign = await RedisWake.SubscribeAsync(
            agent, RedisKeys.StepPushedChannel("another-job"), NullLogger.Instance);
        own.Subscribed.Should().BeTrue("the per-job user subscribes to its own job's channel");
        foreign.Subscribed.Should().BeFalse("another job's channel is refused, and the waiter polls");

        await using var server = await RedisWake.SubscribeAsync(admin, RedisKeys.ResultPushedChannel(jobId), NullLogger.Instance);
        var serverWaiting = server.WaitAsync(TestWaits.Hang, CancellationToken.None);
        var agentWaiting = own.WaitAsync(TestWaits.Hang, CancellationToken.None);
        RedisWake.Publish(admin, RedisKeys.StepPushedChannel(jobId));
        RedisWake.Publish(agent, RedisKeys.ResultPushedChannel(jobId));

        (await agentWaiting.OrHang("the server's step publish")).Should().BeTrue();
        (await serverWaiting.OrHang("the agent's result publish")).Should().BeTrue("the per-job user may publish its own job");
    }

    [Fact]
    public async Task Wake_NoSubscriber_IsNotSubscribedAndPublishesNothing()
    {
        var multiplexer = new Mock<IConnectionMultiplexer>().Object; // a loose mock has no subscriber
        await using var wake = await RedisWake.SubscribeAsync(multiplexer, "sandbox:j:in:pushed", NullLogger.Instance);

        RedisWake.Publish(multiplexer, "sandbox:j:in:pushed");

        wake.Subscribed.Should().BeFalse("without pub/sub the waiter polls at its fallback interval");
    }

    private async Task<ConnectionMultiplexer> ConnectAsJobUser(IConnectionMultiplexer admin, string jobId)
    {
        var password = Guid.NewGuid().ToString("N");
        object[] args = ["SETUSER", SandboxBusAcl.UserName(jobId), .. SandboxBusAcl.Rules(jobId, password)];
        await admin.GetDatabase().ExecuteAsync("ACL", args);
        return await ConnectionMultiplexer.ConnectAsync(
            $"{fixture.ConnectionString},user={SandboxBusAcl.UserName(jobId)},password={password},tiebreaker=,configChannel=");
    }
}
