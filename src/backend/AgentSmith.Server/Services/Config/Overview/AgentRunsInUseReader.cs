using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models.ConfigOverview;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>
/// 2026-12-06-6e96a: each agent of the loaded configuration with the ModelRunSlot rows held on its deployment
/// (<see cref="ModelRunSlotKey.For"/>) — so agents on one deployment share the count — and the limit
/// <see cref="ConfiguredAgents.LimitFor"/> states for that deployment.
/// </summary>
public sealed class AgentRunsInUseReader(IConfigurationLoader loader, IUnitOfWork unitOfWork) : IAgentRunsInUseReader
{
    public async Task<IReadOnlyList<AgentRunsInUseView>> ReadAsync(CancellationToken cancellationToken)
    {
        var config = loader.LoadConfig(string.Empty);
        var held = await unitOfWork.Set<ModelRunSlot>().AsNoTracking().GroupBy(s => s.Key)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        var agents = ConfiguredAgents.Of(config);
        return [.. config.Agents.OrderBy(a => a.Key, StringComparer.Ordinal).Select(a =>
        {
            var key = ModelRunSlotKey.For(a.Value);
            return new AgentRunsInUseView(a.Key, held.GetValueOrDefault(key), agents.LimitFor(key, a.Value.MaxConcurrentRuns));
        })];
    }
}
