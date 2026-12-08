using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3e: the serialisation of a PoC's preview runs — the same compare-and-swap as <see cref="PocRunGateRepository"/>
/// on its own column Poc.PreviewRunId, so a running publish never blocks a wake. In ONE transaction a wake of a preview that
/// holds no slot first takes one (<see cref="PocPreviewSlotRepository.TakeAsync"/>), then moves PreviewRunId — only when it
/// and the state are unchanged since read — writes the preview waking and active now, and inserts the queued run row. A lost
/// step rolls the slot back with it.
/// </summary>
public sealed class PocPreviewGateRepository(
    IUnitOfWork unitOfWork, InitRunRepository runs, PocRunGateRepository gate, PocPreviewSlotRepository slots, TimeProvider clock)
{
    public async Task<PocPreviewClaim> ClaimAsync(PocClaimRequest request, bool wake, int? maxAwake, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == request.PocId)
            .Select(p => new { p.PreviewRunId, p.PreviewState }).FirstOrDefaultAsync(ct);
        if (row is null) return PocPreviewClaim.HeldBy(null);
        if (row.PreviewRunId is { } held && await gate.IsLiveAsync(held, request.StaleAfter, ct)) return PocPreviewClaim.HeldBy(held);
        if (wake) await slots.EnsureAsync(ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        if (wake && !PocPreviewStates.HoldsSlot(row.PreviewState) && !await slots.TakeAsync(maxAwake, ct))
        {
            await transaction.RollbackAsync(ct);
            return PocPreviewClaim.NoSlot;
        }
        if (await MoveAsync(request, row.PreviewRunId, row.PreviewState, wake, ct) == 0)
        {
            await transaction.RollbackAsync(ct);
            return PocPreviewClaim.HeldBy(await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == request.PocId).Select(p => p.PreviewRunId).FirstOrDefaultAsync(ct));
        }
        await runs.CreateQueuedRunAsync(request.RunId, request.Project, request.Pipeline, request.Repos, request.Summary, ct);
        await transaction.CommitAsync(ct);
        return PocPreviewClaim.Taken;
    }

    /// <summary>2026-12-07-77d3f: moves PreviewRunId to a run that already exists (a draft's removal) with the same
    /// compare-and-swap, never over a live preview run; null when moved (or already its), else the live run holding it.</summary>
    public async Task<string?> TakeOverAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++) // not a limit: a second read after a wake moved the column meanwhile
        {
            var held = await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId).Select(p => p.PreviewRunId).FirstOrDefaultAsync(ct);
            if (held == runId) return null;
            if (held is not null && await gate.IsLiveAsync(held, staleAfter, ct)) return held;
            if (await unitOfWork.Set<Poc>().Where(p => p.Id == pocId && p.PreviewRunId == held)
                    .ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewRunId, runId), ct) == 1)
                return null;
        }
        return await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId).Select(p => p.PreviewRunId).FirstOrDefaultAsync(ct);
    }

    private Task<int> MoveAsync(PocClaimRequest request, string? held, string? state, bool wake, CancellationToken ct)
    {
        var rows = unitOfWork.Set<Poc>().Where(p => p.Id == request.PocId && p.PreviewRunId == held && p.PreviewState == state);
        var now = clock.GetUtcNow().UtcTicks;
        return wake
            ? rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewRunId, request.RunId)
                .SetProperty(p => p.PreviewState, PocPreviewStates.Waking).SetProperty(p => p.PreviewActiveAtTicks, now), ct)
            : rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewRunId, request.RunId), ct);
    }
}
