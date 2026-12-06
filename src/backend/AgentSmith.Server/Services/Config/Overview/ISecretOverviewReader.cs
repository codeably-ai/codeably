using AgentSmith.Server.Models.ConfigOverview;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>2026-12-06-6e96a: the overview's secrets section — per catalog secret, whether a value is set.</summary>
public interface ISecretOverviewReader
{
    Task<IReadOnlyList<SecretOverviewView>> ReadAsync(CancellationToken cancellationToken);
}
