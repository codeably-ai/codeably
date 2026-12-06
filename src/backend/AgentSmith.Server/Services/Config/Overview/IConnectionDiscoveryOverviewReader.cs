using AgentSmith.Server.Models.ConfigOverview;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>2026-12-06-6e96a: the overview's discovery section — every catalog connection's recorded discovery.</summary>
public interface IConnectionDiscoveryOverviewReader
{
    Task<IReadOnlyList<ConnectionDiscoveryOverview>> ReadAsync(CancellationToken cancellationToken);
}
