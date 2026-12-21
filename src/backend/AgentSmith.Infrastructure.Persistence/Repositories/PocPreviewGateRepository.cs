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
/// inserts the queued run row. A lost step rolls the slot back with it. 2026-12-20-7534j: a claim works on a Previews row by
/// its id; a ticket branch preview's wake takes its project's slot in the same transaction, after the installation's.
/// </summary>
public sealed class PocPreviewGateRepository(
    IUnitOfWork unitOfWork, InitRunRepository runs, PocRunGateRepository gate, PocPreviewSlotRepository slots, PocPreviewRowRepository previews,
    TimeProvider clock)
{
    /// <summary>A PoC's preview — <see cref="PocClaimRequest.PocId"/> names the PoC, whose row is created when missing.</summary>
    public async Task<PocPreviewClaim> ClaimAsync(PocClaimRequest request, bool wake, int? maxAwake, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return await previews.EnsureAsync(request.PocId, ct) is { } id
            ? await ClaimAsync(id, request, wake, new PreviewBounds(maxAwake), ct)
            : PocPreviewClaim.HeldBy(null);
    }

    /// <summary>2026-12-20-7534j: the preview of row <paramref name="id"/>; <see cref="PocClaimRequest.PocId"/> is not read.</summary>
    public async Task<PocPreviewClaim> ClaimAsync(PreviewId id, PocClaimRequest request, bool wake, PreviewBounds bounds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(bounds);
        var row = await Row(id).AsNoTracking().Select(p => new { p.RunId, p.State, p.Project }).FirstOrDefaultAsync(ct);
        if (row is null) return PocPreviewClaim.HeldBy(null);
        if (row.RunId is { } held && await gate.IsLiveAsync(held, request.StaleAfter, ct)) return PocPreviewClaim.HeldBy(held);
        var slotted = wake && !PocPreviewStates.HoldsSlot(row.State);
        if (slotted) await EnsureCountersAsync(row.Project, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        if (slotted && !await slots.TakeAsync(bounds.MaxAwake, ct))
            return await RolledBackAsync(transaction, () => Task.FromResult(PocPreviewClaim.NoSlot), ct);
        if (slotted && row.Project is { } project && !await slots.TakeAsync(bounds.MaxAwakePerProject, ct, project))
            return await RolledBackAsync(transaction, () => Task.FromResult(PocPreviewClaim.NoProjectSlot), ct);
        if (await MoveAsync(id, request, row.RunId, row.State, wake, ct) == 0)
            return await RolledBackAsync(transaction, async () => PocPreviewClaim.HeldBy(await HeldAsync(id, ct)), ct);
        await runs.CreateQueuedRunAsync(request.RunId, request.Project, request.Pipeline, request.Repos, request.Summary, ct);
        await transaction.CommitAsync(ct);
        return PocPreviewClaim.Taken;
    }

    /// <summary>2026-12-07-77d3f: moves the preview's RunId to a run that already exists (a draft's removal) with the same
    /// compare-and-swap, never over a live preview run; null when moved (or already its), else the live run holding it.</summary>
    public async Task<string?> TakeOverAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct) =>
        await previews.EnsureAsync(pocId, ct) is { } id ? await TakeOverAsync(id, runId, staleAfter, ct) : null;

    /// <summary>2026-12-20-7534j: the same on a Previews row by its id (a branch preview's removal, 2026-12-21-5fc2).</summary>
    public async Task<string?> TakeOverAsync(PreviewId id, string runId, TimeSpan staleAfter, CancellationToken ct)
    {
        for (var attempt = 0; attempt < 2; attempt++) // not a limit: a second read after a wake moved the column meanwhile
        {
            var held = await HeldAsync(id, ct);
            if (held == runId) return null;
            if (held is not null && await gate.IsLiveAsync(held, staleAfter, ct)) return held;
            if (await Row(id).Where(p => p.RunId == held).ExecuteUpdateAsync(set => set.SetProperty(p => p.RunId, runId), ct) == 1)
                return null;
        }
        return await HeldAsync(id, ct);
    }

    // The counters exist before the transaction: a failed insert would abort it on PostgreSQL.
    private async Task EnsureCountersAsync(string? project, CancellationToken ct)
    {
        await slots.EnsureAsync(ct);
        if (project is not null) await slots.EnsureAsync(ct, project);
    }

    private Task<int> MoveAsync(PreviewId id, PocClaimRequest request, string? held, string? state, bool wake, CancellationToken ct)
    {
        var rows = Row(id).Where(p => p.RunId == held && p.State == state);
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

    private Task<string?> HeldAsync(PreviewId id, CancellationToken ct) =>
        Row(id).AsNoTracking().Select(p => p.RunId).FirstOrDefaultAsync(ct);

    private IQueryable<Preview> Row(PreviewId id) => unitOfWork.Set<Preview>().Where(p => p.Id == id.Value);
}
