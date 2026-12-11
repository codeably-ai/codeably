using System.Text.Json;
using AgentSmith.Sandbox.Wire;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace AgentSmith.Server.Services.Sandbox;

/// <summary>
/// The job's result list, read one result at a time. Split out of <see cref="SandboxRedisChannel"/>
/// (2026-10-13-3890d) when the channel took on serialising its callers. 2026-12-11-f9c6b: it also holds the
/// wake the agent publishes after pushing a result, subscribed once before the first pop.
/// </summary>
internal sealed class SandboxResultList(
    IConnectionMultiplexer multiplexer, string jobId, ILogger logger, IWireProtocolWatcher protocol) : IAsyncDisposable
{
    private readonly IDatabase database = multiplexer.GetDatabase();
    private Task<RedisWake>? _wake;

    public Task SubscribeAsync() => Wake();

    /// <summary>Returns when the agent published a result, or after <paramref name="fallback"/>.</summary>
    public async Task WaitAsync(TimeSpan fallback, CancellationToken cancellationToken) =>
        await (await Wake()).WaitAsync(fallback, cancellationToken);

    public async ValueTask DisposeAsync()
    {
        if (_wake is not null) await (await _wake).DisposeAsync();
    }

    private Task<RedisWake> Wake()
    {
        if (_wake is { } existing) return existing;
        var subscribing = RedisWake.SubscribeAsync(multiplexer, RedisKeys.ResultPushedChannel(jobId), logger);
        return Interlocked.CompareExchange(ref _wake, subscribing, null) ?? subscribing;
    }

    public async Task<StepResult?> TryPopAsync(Guid stepId)
    {
        var key = RedisKeys.ResultsKey(jobId);
        var value = await database.ListRightPopAsync(key);
        if (value.IsNull) return null;

        var result = JsonSerializer.Deserialize<StepResult>((string)value!, WireFormat.Json);
        if (result is null) return null;
        // 2026-08-25-0d01: every step produces exactly one result, so this is the one place
        // that hears from every agent that talks at all. What it declares here is the only
        // evidence about the protocol an agent actually speaks — a tag is not evidence.
        protocol.Observe(result.SchemaVersion);
        if (result.StepId == stepId) return result;

        logger.LogWarning("Discarded stale StepResult for step {StepId} (waiting for {WaitingFor})",
            result.StepId, stepId);
        return null;
    }
}
