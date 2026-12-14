using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3e: a PoC's preview columns. A state change is a compare-and-swap on the state read, and one that leaves a
/// slot-holding state for one that holds none gives the slot back in the same transaction, so a slot is returned once.
/// </summary>
public sealed class PocPreviewRepository(IUnitOfWork unitOfWork, PocPreviewSlotRepository slots, TimeProvider clock)
{
    public Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId)
            .Select(p => new PocPreviewSubject(p.Id, p.Name, p.Address, p.Target, p.Branch, p.Folder, p.DatabaseKind,
                p.PreviewState, p.PreviewActiveAtTicks, p.PreviewTemplateVersion, p.PreviewOrigin, p.PlainVariablesJson))
            .FirstOrDefaultAsync(ct);

    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking()
            .Where(p => p.Id != self && p.Target == target && ((p.LiveName != null && p.Address == address) || p.Name == key))
            .Select(p => p.Name).FirstOrDefaultAsync(ct);

    public async Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var old = await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId).Select(p => p.PreviewState).FirstOrDefaultAsync(ct);
        var rows = unitOfWork.Set<Poc>().Where(p => p.Id == pocId && p.PreviewState == old);
        var moved = templateVersion is null
            ? await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewState, state), ct)
            : await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewState, state).SetProperty(p => p.PreviewTemplateVersion, templateVersion), ct);
        if (moved == 1 && PocPreviewStates.HoldsSlot(old) && !PocPreviewStates.HoldsSlot(state)) await slots.GiveBackAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct) =>
        unitOfWork.Set<Poc>().Where(p => p.Id == pocId).ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewRendered, rendered), ct);

    /// <summary>2026-12-07-77d3e: remembers the dashboard origin the workspace asked from; true when it changed.</summary>
    public async Task<bool> RememberOriginAsync(long pocId, string origin, CancellationToken ct) =>
        await unitOfWork.Set<Poc>().Where(p => p.Id == pocId && (p.PreviewOrigin == null || p.PreviewOrigin != origin))
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewOrigin, origin), ct) == 1;

    public Task TouchAsync(long pocId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().Where(p => p.Id == pocId)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewActiveAtTicks, clock.GetUtcNow().UtcTicks), ct);

    /// <summary>The previews holding a slot (waking, awake, unsynced, failed) — what the sleeper looks at on every pass.</summary>
    public async Task<IReadOnlyList<PocPreviewHolder>> HoldersAsync(CancellationToken ct)
    {
        string?[] holding = [PocPreviewStates.Waking, PocPreviewStates.Syncing, PocPreviewStates.Awake, PocPreviewStates.Unsynced, PocPreviewStates.Failed];
        return await unitOfWork.Set<Poc>().AsNoTracking().Where(p => holding.Contains(p.PreviewState))
            .Select(p => new PocPreviewHolder(p.Id, p.PreviewState!, p.PreviewActiveAtTicks, p.PreviewRunId)).ToListAsync(ct);
    }

    /// <summary>After the PoC's deployment was deleted: its preview went with it — no state, and its slot given back.</summary>
    public async Task ForgetAsync(long pocId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var old = await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId).Select(p => p.PreviewState).FirstOrDefaultAsync(ct);
        var moved = await unitOfWork.Set<Poc>().Where(p => p.Id == pocId && p.PreviewState == old)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.PreviewState, (string?)null), ct);
        if (moved == 1 && PocPreviewStates.HoldsSlot(old)) await slots.GiveBackAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
