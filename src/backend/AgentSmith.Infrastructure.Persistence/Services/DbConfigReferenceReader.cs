using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>
/// 2026-12-06-6e96a: the stored config reference graph, read from the ConfigRef rows <see cref="ConfigEdgeWriter"/> writes —
/// every edge once, in a stable order.
/// </summary>
public sealed class DbConfigReferenceReader(IServiceScopeFactory scopeFactory) : IConfigReferenceReader
{
    public async Task<IReadOnlyList<ConfigReference>> ReadAllAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var rows = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<ConfigRef>().AsNoTracking()
            .Select(r => new { r.FromType, r.FromId, r.ToType, r.ToId })
            .Distinct()
            .OrderBy(r => r.FromType).ThenBy(r => r.FromId).ThenBy(r => r.ToType).ThenBy(r => r.ToId)
            .ToListAsync(cancellationToken);
        return [.. rows.Select(r => new ConfigReference(r.FromType, r.FromId, r.ToType, r.ToId))];
    }
}
