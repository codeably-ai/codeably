using AgentSmith.Contracts.Pocs;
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
/// as it did on the Poc row. 2026-12-20-7534j: answers the row's id; and creates a ticket branch's row on its first wake
/// the same way, unique per (Project, Ticket).
/// </summary>
public sealed class PocPreviewRowRepository(IUnitOfWork unitOfWork, ILogger<PocPreviewRowRepository> logger)
{
    /// <summary>The id of the PoC's row, created when missing; null when there is no such PoC.</summary>
    public async Task<PreviewId?> EnsureAsync(long pocId, CancellationToken ct)
    {
        if (await PocRowAsync(pocId, ct) is not { } held) return null;
        if (held > 0) return new PreviewId(held);
        await InsertAsync(new Preview { Kind = PreviewKinds.Poc, PocId = pocId }, $"PoC {pocId}", ct);
        return await PocRowAsync(pocId, ct) is > 0 and var id ? new PreviewId(id) : throw new InvalidOperationException($"The preview row of PoC {pocId} was not created");
    }

    /// <summary>2026-12-20-7534j: the id of the ticket branch's row, created with <paramref name="place"/> when missing; an
    /// existing row keeps the place it was created with.</summary>
    public async Task<PreviewId> EnsureBranchAsync(BranchPreviewPlace place, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (await BranchRowAsync(place, ct) is { } held) return new PreviewId(held);
        await InsertAsync(new Preview
        {
            Kind = PreviewKinds.Branch, Project = place.Project, Ticket = place.Ticket, Branch = place.Branch, Repo = place.Repo,
            Folder = place.Folder, Target = place.Target, Key = place.Key,
        }, $"ticket {place.Project}/{place.Ticket}", ct);
        return await BranchRowAsync(place, ct) is { } id ? new PreviewId(id) : throw new InvalidOperationException($"The preview row of ticket {place.Project}/{place.Ticket} was not created");
    }

    // A lost insert is the row another writer created; the caller reads it again and throws when it is still missing.
    private async Task InsertAsync(Preview preview, string whose, CancellationToken ct)
    {
        var row = unitOfWork.Set<Preview>().Add(preview);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            logger.LogDebug(ex, "The preview row of {Whose} was not inserted; another writer may have created it", whose);
        }
        finally
        {
            row.State = EntityState.Detached;
        }
    }

    // The row's id, 0: the PoC has no row; null: there is no such PoC.
    private Task<long?> PocRowAsync(long pocId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId).Select(p => (long?)(p.Preview == null ? 0 : p.Preview.Id)).FirstOrDefaultAsync(ct);

    private Task<long?> BranchRowAsync(BranchPreviewPlace place, CancellationToken ct) =>
        unitOfWork.Set<Preview>().AsNoTracking().Where(p => p.Project == place.Project && p.Ticket == place.Ticket)
            .Select(p => (long?)p.Id).FirstOrDefaultAsync(ct);
}
