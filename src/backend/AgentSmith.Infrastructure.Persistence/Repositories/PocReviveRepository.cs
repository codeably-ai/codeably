using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-15-1de8b: a refused Poc row brought back to importing — by a new import at its address or by a fixed
/// ZIP from its page — with the owner's per-person count re-checked the way <see cref="PocImportRepository.InsertAsync"/>
/// re-checks a new row's.</summary>
public sealed class PocReviveRepository(IUnitOfWork unitOfWork, PocImportRepository imports)
{
    /// <summary>A refused PoC goes back to importing (2026-12-01-b518d), under <paramref name="title"/> when one is given
    /// (a new import at its address) or its own (2026-12-15-1de8b: a fixed ZIP from its page); its key and folder stay.
    /// With a <paramref name="limit"/>, its OWNER's live PoCs on the target are re-counted in the same transaction, which
    /// rolls back when they are over.</summary>
    public async Task<PocReviveOutcome> ReviveAsync(long pocId, string? title, int? limit, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var changed = await unitOfWork.Set<Poc>().Where(p => p.Id == pocId && p.State == PocStates.Refused)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.State, PocStates.Importing)
                .SetProperty(p => p.Title, p => title ?? p.Title), ct);
        if (changed == 0) return PocReviveOutcome.NotRefused;
        if (limit is { } most)
        {
            var row = await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId)
                .Select(p => new { p.Owner, p.Target }).SingleAsync(ct);
            if (await imports.LiveCountAsync(row.Owner, row.Target, ct) > most)
            {
                await transaction.RollbackAsync(ct);
                return PocReviveOutcome.OverLimit;
            }
        }
        await transaction.CommitAsync(ct);
        return PocReviveOutcome.Revived;
    }
}
