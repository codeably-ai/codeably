using AgentSmith.Contracts.Services;
using AgentSmith.Server.Models.ConfigOverview;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>
/// 2026-12-06-6e96a: what is recorded of each catalog connection's discovery, read from the shared store only — unlike
/// <see cref="ConnectionDiscoveryReader"/>, a connection nothing was recorded for is not discovered here.
/// </summary>
public sealed class ConnectionDiscoveryOverviewReader(IConfigStore configStore, IConnectionRepoSnapshotStore store)
    : IConnectionDiscoveryOverviewReader
{
    public async Task<IReadOnlyList<ConnectionDiscoveryOverview>> ReadAsync(CancellationToken cancellationToken)
    {
        var views = new List<ConnectionDiscoveryOverview>();
        foreach (var connection in configStore.GetConnections())
        {
            var status = await store.TryGetDiscoveryAsync(connection.Id, cancellationToken);
            views.Add(new ConnectionDiscoveryOverview(
                connection.Id, status?.RepoCount, status?.DiscoveredAt, status?.LastAttemptAt, status?.LastError));
        }
        return views;
    }
}
