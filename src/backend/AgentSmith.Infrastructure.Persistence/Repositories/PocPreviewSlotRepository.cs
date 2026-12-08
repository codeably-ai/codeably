using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3e: the installation's awake counter (PocPreviewSlots, one row). <see cref="TakeAsync"/> is one
/// UPDATE … SET Awake = Awake + 1 WHERE Awake &lt; @max — one row changed is a slot on every provider, so two wakes at
/// max − 1 let exactly one through; null bounds nothing. <see cref="GiveBackAsync"/> never goes below zero;
/// <see cref="SetAsync"/> is the sleeper's recount, a compare-and-swap on the count it read first. The row is not seeded (a data archive is written into an empty
/// database only): <see cref="EnsureAsync"/> creates it before a claim's transaction, and the recount creates it too.
/// </summary>
public sealed class PocPreviewSlotRepository(IUnitOfWork unitOfWork)
{
    public async Task<bool> TakeAsync(int? max, CancellationToken ct)
    {
        var slots = unitOfWork.Set<PocPreviewSlot>().Where(s => s.Id == PocPreviewSlot.TheRow);
        if (max is { } bound) slots = slots.Where(s => s.Awake < bound);
        return await slots.ExecuteUpdateAsync(set => set.SetProperty(s => s.Awake, s => s.Awake + 1), ct) == 1;
    }

    public Task GiveBackAsync(CancellationToken ct) =>
        unitOfWork.Set<PocPreviewSlot>().Where(s => s.Id == PocPreviewSlot.TheRow && s.Awake > 0)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.Awake, s => s.Awake - 1), ct);

    /// <summary>Writes the recount <paramref name="awake"/> only while the counter still holds <paramref name="before"/> — one
    /// UPDATE … WHERE Awake = @before, so a take or give-back between the read and the write is never overwritten. True when
    /// it was written.</summary>
    public async Task<bool> SetAsync(int before, int awake, CancellationToken ct)
    {
        await EnsureAsync(ct);
        return await unitOfWork.Set<PocPreviewSlot>().Where(s => s.Id == PocPreviewSlot.TheRow && s.Awake == before)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.Awake, awake), ct) == 1;
    }

    /// <summary>Creates the counter row at 0 when it is missing; a second creator losing the race is the row existing.</summary>
    public async Task EnsureAsync(CancellationToken ct)
    {
        var set = unitOfWork.Set<PocPreviewSlot>();
        if (await set.AsNoTracking().AnyAsync(s => s.Id == PocPreviewSlot.TheRow, ct)) return;
        var row = set.Add(new PocPreviewSlot { Id = PocPreviewSlot.TheRow, Awake = 0 });
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            row.State = EntityState.Detached;
            // another wake or the sleeper created it between the read and the insert; anything else is not that and goes on
            if (!await set.AsNoTracking().AnyAsync(s => s.Id == PocPreviewSlot.TheRow, ct)) throw;
        }
        finally
        {
            row.State = EntityState.Detached;
        }
    }

    public Task<int> AwakeAsync(CancellationToken ct) =>
        unitOfWork.Set<PocPreviewSlot>().AsNoTracking().Where(s => s.Id == PocPreviewSlot.TheRow).Select(s => s.Awake).FirstOrDefaultAsync(ct);
}
