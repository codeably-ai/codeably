using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534e: the requests for access to a PoC over a scoped unit of work — one open request per person and PoC, and
/// a state that leaves open once: of a maker's accept and another's decline, one wins.
/// </summary>
public sealed class PocAccessRequestRepository(IUnitOfWork unitOfWork)
{
    /// <summary>Stores an open request; false when this person already has one open for the PoC.</summary>
    public async Task<bool> AddOpenAsync(PocAccessRequest row, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (await Open(row.PocId).AnyAsync(r => r.Principal == row.Principal, ct)) return false;
        row.State = PocAccessRequestStates.Open;
        unitOfWork.Add(row);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>The PoC's open requests, oldest first.</summary>
    public async Task<IReadOnlyList<PocAccessRequest>> OpenAsync(long pocId, CancellationToken ct) =>
        await Open(pocId).OrderBy(r => r.AtTicks).ThenBy(r => r.Id).ToListAsync(ct);

    /// <summary>One open request of the PoC, or null.</summary>
    public Task<PocAccessRequest?> FindOpenAsync(long pocId, long requestId, CancellationToken ct) =>
        Open(pocId).FirstOrDefaultAsync(r => r.Id == requestId, ct);

    /// <summary>Closes an open request as accepted or declined; false when it was no longer open.</summary>
    public async Task<bool> SettleAsync(long requestId, string state, CancellationToken ct) =>
        await unitOfWork.Set<PocAccessRequest>().Where(r => r.Id == requestId && r.State == PocAccessRequestStates.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.State, state), ct) == 1;

    private IQueryable<PocAccessRequest> Open(long pocId) =>
        unitOfWork.Set<PocAccessRequest>().AsNoTracking().Where(r => r.PocId == pocId && r.State == PocAccessRequestStates.Open);
}
