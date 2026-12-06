using AgentSmith.Server.Models.ConfigOverview;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>2026-12-06-6e96a: the overview's runs-in-use section — per configured agent, the model places held now.</summary>
public interface IAgentRunsInUseReader
{
    Task<IReadOnlyList<AgentRunsInUseView>> ReadAsync(CancellationToken cancellationToken);
}
