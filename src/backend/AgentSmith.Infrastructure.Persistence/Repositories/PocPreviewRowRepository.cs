using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-21-20d2: creates a PoC's Previews row before the first write to it — a claim, a take-over, a remembered origin,
/// a state, a render or a touch — as <see cref="PocPreviewSlotRepository.EnsureAsync"/> creates the counter row: outside
/// any transaction, because a failed insert aborts a PostgreSQL transaction and the slot with it. A second creator losing
/// the race is the row existing (the unique PocId); a PoC that does not exist gets none, so a write to it changes nothing,
/// as it did on the Poc row.
/// </summary>
public sealed class PocPreviewRowRepository(IUnitOfWork unitOfWork, ILogger<PocPreviewRowRepository> logger)
{
    public async Task EnsureAsync(long pocId, CancellationToken ct)
    {
        if (await HasRowAsync(pocId, ct) is not false) return;
        var row = unitOfWork.Set<Preview>().Add(new Preview { Kind = PreviewKinds.Poc, PocId = pocId });
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogDebug(ex, "The preview row of PoC {PocId} was not inserted; another writer may have created it", pocId);
            if (await HasRowAsync(pocId, ct) is false) throw;
        }
        finally
        {
            row.State = EntityState.Detached;
        }
    }

    // True: the PoC has its row; false: it has none; null: there is no such PoC.
    private Task<bool?> HasRowAsync(long pocId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId).Select(p => (bool?)(p.Preview != null)).FirstOrDefaultAsync(ct);
}
