using AgentSmith.Contracts.Services;
using StackExchange.Redis;

namespace AgentSmith.Server.Services.Adapters;

/// <summary>
/// 2026-12-07-dce3c: whether a Slack event is delivered for the first time, across replicas. Slack retries a delivery
/// it thinks failed with the same event_id; the first to claim the id in Redis takes the event, and the key is never
/// released, so it expires on its own. A Redis failure lets the event through: a duplicate turn is better than a
/// dropped message.
/// </summary>
public sealed class SlackEventReceipts(IRedisClaimLock locks, ILogger<SlackEventReceipts> logger)
{
    internal const string KeyPrefix = "agentsmith:chat:slack-event:";

    internal static readonly TimeSpan Held = TimeSpan.FromHours(1); // not a limit: outlives Slack's three retries, minutes after the first

    /// <summary>True when this delivery took the event, false when another delivery of it already did.</summary>
    public async Task<bool> FirstAsync(string eventId)
    {
        try
        {
            return await locks.TryAcquireAsync(KeyPrefix + eventId, Held, CancellationToken.None) is not null;
        }
        catch (Exception ex) when (ex is RedisException or TimeoutException)
        {
            logger.LogWarning(ex, "Could not claim Slack event {EventId} in Redis; dispatching it, a retry may be answered twice", eventId);
            return true;
        }
    }
}
