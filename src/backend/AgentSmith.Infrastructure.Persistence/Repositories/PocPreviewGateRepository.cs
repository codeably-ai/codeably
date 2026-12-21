using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3e: the serialisation of a PoC's preview runs — the same compare-and-swap as <see cref="PocRunGateRepository"/>
/// on its own column, 2026-12-21-20d2 the RunId of the PoC's Previews row, so a running publish never blocks a wake. The row
/// and the slot counter are created first, outside the transaction (<see cref="PocPreviewRowRepository"/>). In ONE
/// transaction a wake of a preview that holds no slot first takes one (<see cref="PocPreviewSlotRepository.TakeAsync"/>),
/// then moves RunId — only when it and the state are unchanged since read — writes the preview waking and active now, and
/// inserts the queued run row. A lost step rolls the slot back with it.
/// </summary>
public sealed class PocPreviewGateRepository(
    IUnitOfWork unitOfWork, InitRunRepository runs, PocRunGateRepository gate, PocPreviewSlotRepository slots, PocPreviewRowRepository previews,
    TimeProvider clock)
{
    public async Task<PocPreviewClaim> ClaimAsync(PocClaimRequest request, bool wake, int? maxAwake, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == request.PocId)
            .Select(p => new { p.Preview!.RunId, p.Preview.State }).FirstOrDefaultAsync(ct);
        if (row is null) return PocPreviewClaim.HeldBy(null);
        if (row.RunId is { } held && await gate.IsLiveAsync(held, request.StaleAfter, ct)) return PocPreviewClaim.HeldBy(held);
        await previews.EnsureAsync(request.PocId, ct);
        if (wake) await slots.EnsureAsync(ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        if (wake && !PocPreviewStates.HoldsSlot(row.State) && !await slots.TakeAsync(maxAwake, ct))
            return await RolledBackAsync(transaction, () => Task.FromResult(PocPreviewClaim.NoSlot), ct);
        if (await MoveAsync(request, row.RunId, row.State, wake, ct) == 0)
            return await RolledBackAsync(transaction, async () => PocPreviewClaim.HeldBy(await HeldAsync(request.PocId, ct)), ct);
        await runs.CreateQueuedRunAsync(request.RunId, request.Project, request.Pipeline, request.Repos, request.Summary, ct);
        await transaction.CommitAsync(ct);
        return PocPreviewClaim.Taken;
    }

    /// <summary>2026-12-07-77d3f: moves the preview's RunId to a run that already exists (a draft's removal) with the same
    /// compare-and-swap, never over a live preview run; null when moved (or already its), else the live run holding it.</summary>
    public async Task<string?> TakeOverAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct)
    {
        await previews.EnsureAsync(pocId, ct);
        for (var attempt = 0; attempt < 2; attempt++) // not a limit: a second read after a wake moved the column meanwhile
        {
            var held = await HeldAsync(pocId, ct);
            if (held == runId) return null;
            if (held is not null && await gate.IsLiveAsync(held, staleAfter, ct)) return held;
            if (await Row(pocId).Where(p => p.RunId == held).ExecuteUpdateAsync(set => set.SetProperty(p => p.RunId, runId), ct) == 1)
                return null;
        }
        return await HeldAsync(pocId, ct);
    }

    private Task<int> MoveAsync(PocClaimRequest request, string? held, string? state, bool wake, CancellationToken ct)
    {
        var rows = Row(request.PocId).Where(p => p.RunId == held && p.State == state);
        var now = clock.GetUtcNow().UtcTicks;
        return wake
            ? rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.RunId, request.RunId)
                .SetProperty(p => p.State, PocPreviewStates.Waking).SetProperty(p => p.ActiveAtTicks, now), ct)
            : rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.RunId, request.RunId), ct);
    }

    // A lost step rolls the slot back; the answer is read after the rollback.
    private static async Task<PocPreviewClaim> RolledBackAsync(
        IDbContextTransaction transaction, Func<Task<PocPreviewClaim>> answer, CancellationToken ct)
    {
        await transaction.RollbackAsync(ct);
        return await answer();
    }

    private Task<string?> HeldAsync(long pocId, CancellationToken ct) =>
        Row(pocId).AsNoTracking().Select(p => p.RunId).FirstOrDefaultAsync(ct);

    private IQueryable<Preview> Row(long pocId) => unitOfWork.Set<Preview>().Where(p => p.PocId == pocId);
}
