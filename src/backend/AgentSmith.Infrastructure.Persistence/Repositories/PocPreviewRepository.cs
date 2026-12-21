using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3e: a PoC's preview state — 2026-12-21-20d2: its Previews row, created by the first write
/// (<see cref="PocPreviewRowRepository"/>); a PoC with none reads as never woken. A state change is a compare-and-swap on
/// the state read, and one that leaves a slot-holding state for one that holds none gives the slot back in the same
/// transaction, so a slot is returned once.
/// </summary>
public sealed class PocPreviewRepository(IUnitOfWork unitOfWork, PocPreviewSlotRepository slots, PocPreviewRowRepository previews, TimeProvider clock)
{
    public Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Id == pocId)
            .Select(p => new PocPreviewSubject(p.Id, p.Name, p.Address, p.Target, p.Branch, p.Folder, p.DatabaseKind,
                p.Preview!.State, p.Preview.ActiveAtTicks, p.Preview.TemplateVersion, p.Preview.Origin, p.PlainVariablesJson))
            .FirstOrDefaultAsync(ct);

    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking()
            .Where(p => p.Id != self && p.Target == target && ((p.LiveName != null && p.Address == address) || p.Name == key))
            .Select(p => p.Name).FirstOrDefaultAsync(ct);

    public async Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct)
    {
        await previews.EnsureAsync(pocId, ct);
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var old = await Row(pocId).AsNoTracking().Select(p => p.State).FirstOrDefaultAsync(ct);
        var rows = Row(pocId).Where(p => p.State == old);
        var moved = templateVersion is null
            ? await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, state), ct)
            : await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, state).SetProperty(p => p.TemplateVersion, templateVersion), ct);
        if (moved == 1 && PocPreviewStates.HoldsSlot(old) && !PocPreviewStates.HoldsSlot(state)) await slots.GiveBackAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct)
    {
        await previews.EnsureAsync(pocId, ct);
        await Row(pocId).ExecuteUpdateAsync(set => set.SetProperty(p => p.Rendered, rendered), ct);
    }

    /// <summary>2026-12-07-77d3e: remembers the dashboard origin the workspace asked from; true when it changed.</summary>
    public async Task<bool> RememberOriginAsync(long pocId, string origin, CancellationToken ct)
    {
        await previews.EnsureAsync(pocId, ct);
        return await Row(pocId).Where(p => p.Origin == null || p.Origin != origin)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.Origin, origin), ct) == 1;
    }

    public async Task TouchAsync(long pocId, CancellationToken ct)
    {
        await previews.EnsureAsync(pocId, ct);
        await Row(pocId).ExecuteUpdateAsync(set => set.SetProperty(p => p.ActiveAtTicks, clock.GetUtcNow().UtcTicks), ct);
    }

    /// <summary>The previews holding a slot (waking, awake, unsynced, failed) — what the sleeper looks at on every pass.</summary>
    public async Task<IReadOnlyList<PocPreviewHolder>> HoldersAsync(CancellationToken ct)
    {
        string?[] holding = [PocPreviewStates.Waking, PocPreviewStates.Syncing, PocPreviewStates.Awake, PocPreviewStates.Unsynced, PocPreviewStates.Failed];
        return await unitOfWork.Set<Preview>().AsNoTracking().Where(p => p.Kind == PreviewKinds.Poc && p.PocId != null && holding.Contains(p.State))
            .Select(p => new PocPreviewHolder(p.PocId!.Value, p.State!, p.ActiveAtTicks, p.RunId)).ToListAsync(ct);
    }

    /// <summary>After the PoC's deployment was deleted: its preview went with it — no state, and its slot given back. A PoC
    /// with no row has nothing to forget.</summary>
    public async Task ForgetAsync(long pocId, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var old = await Row(pocId).AsNoTracking().Select(p => p.State).FirstOrDefaultAsync(ct);
        var moved = await Row(pocId).Where(p => p.State == old).ExecuteUpdateAsync(set => set.SetProperty(p => p.State, (string?)null), ct);
        if (moved == 1 && PocPreviewStates.HoldsSlot(old)) await slots.GiveBackAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private IQueryable<Preview> Row(long pocId) => unitOfWork.Set<Preview>().Where(p => p.PocId == pocId);
}
