using AgentSmith.Contracts.Sandbox;
using StackExchange.Redis;

namespace AgentSmith.Server.Services.Sandbox;

/// <summary>2026-12-17-3524a: the PoC git keeper's marks as Redis keys with a lifetime, shared by every replica of one
/// liveness store — the store the reapers judge under.</summary>
public sealed class RedisPocGitKeeperMarks(IConnectionMultiplexer multiplexer) : IPocGitKeeperMarks
{
    public static string KeyOf(string jobId) => $"sandbox:poc-git-keeper:{jobId}";

    public Task MarkAsync(string jobId, CancellationToken cancellationToken) =>
        multiplexer.GetDatabase().StringSetAsync(KeyOf(jobId), "1", IPocGitKeeperMarks.Lifetime, keepTtl: false, When.Always, CommandFlags.None);

    public Task ClearAsync(string jobId, CancellationToken cancellationToken) =>
        multiplexer.GetDatabase().KeyDeleteAsync(KeyOf(jobId));

    public async Task<IReadOnlySet<string>> LiveAsync(IReadOnlyCollection<string> jobIds, CancellationToken cancellationToken)
    {
        var database = multiplexer.GetDatabase();
        var live = new HashSet<string>(StringComparer.Ordinal);
        foreach (var jobId in jobIds)
            if (await database.KeyExistsAsync(KeyOf(jobId))) live.Add(jobId);
        return live;
    }
}
