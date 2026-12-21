using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534b: the connections given to a PoC — read, replaced as one list in one save (a name kept keeps who gave
/// it and when), and the PoCs holding a connection, which a delete of that connection is refused for.
/// </summary>
public sealed class PocConnectionRepository(IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<string>> AssignedAsync(long pocId, CancellationToken ct) =>
        await unitOfWork.Set<PocConnection>().AsNoTracking().Where(c => c.PocId == pocId)
            .OrderBy(c => c.Connection).Select(c => c.Connection).ToListAsync(ct);

    public async Task ReplaceAsync(long pocId, IReadOnlyList<string> connections, string by, long atTicks, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connections);
        var rows = await unitOfWork.Set<PocConnection>().Where(c => c.PocId == pocId).ToListAsync(ct);
        var wanted = connections.ToHashSet(StringComparer.OrdinalIgnoreCase);
        unitOfWork.Set<PocConnection>().RemoveRange(rows.Where(r => !wanted.Contains(r.Connection)));
        var kept = rows.Select(r => r.Connection).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var name in wanted.Where(n => !kept.Contains(n)))
            unitOfWork.Set<PocConnection>().Add(new PocConnection { PocId = pocId, Connection = name, AssignedBy = by, AssignedAtTicks = atTicks });
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>The titles of the PoCs holding this connection, compared case-insensitively like every catalog name.</summary>
    public async Task<IReadOnlyList<string>> HoldersAsync(string connection, CancellationToken ct)
    {
        var lowered = connection.ToLowerInvariant();
        var ids = unitOfWork.Set<PocConnection>().Where(c => c.Connection.ToLower() == lowered).Select(c => c.PocId);
        return await unitOfWork.Set<Poc>().AsNoTracking().Where(p => ids.Contains(p.Id))
            .OrderBy(p => p.Title).Select(p => p.Title).ToListAsync(ct);
    }
}
