using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Server.Models.ConfigOverview;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>2026-12-06-6e96a: the overview's activity section — per project of a scope, its tickets at a glance.</summary>
public interface IProjectActivityReader
{
    Task<IReadOnlyList<ProjectActivityView>> ReadAsync(ProjectScope scope, CancellationToken cancellationToken);
}
