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
/// transaction, so a slot is returned once. 2026-12-20-7534j: every member works on a row by its <see cref="PreviewId"/>; a
/// PoC-keyed one finds (or creates) its PoC's row first. A branch preview leaving a slot-holding state gives its project's
/// slot back too.
/// </summary>
public sealed class PocPreviewRepository(IUnitOfWork unitOfWork, PocPreviewSlotRepository slots, PocPreviewRowRepository previews, TimeProvider clock)
{
    public async Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) =>
        await previews.EnsureAsync(pocId, ct) is { } id ? await ReadAsync(id, ct) : null;

    public async Task<PocPreviewSubject?> ReadAsync(PreviewId id, CancellationToken ct) =>
        await unitOfWork.Set<Poc>().AsNoTracking().Where(p => p.Preview != null && p.Preview.Id == id.Value)
            .Select(p => new PocPreviewSubject(new PreviewId(p.Preview!.Id), p.Id, p.Name, p.Address, p.Target, p.Branch, p.Folder,
                p.DatabaseKind, p.Preview.State, p.Preview.ActiveAtTicks, p.Preview.TemplateVersion, p.Preview.Origin, p.PlainVariablesJson))
            .FirstOrDefaultAsync(ct)
        ?? await Row(id).AsNoTracking().Where(p => p.Kind == PreviewKinds.Branch)
            .Select(p => new PocPreviewSubject(new PreviewId(p.Id), null, p.Key!, p.Key!, p.Target!, p.Branch!, p.Folder ?? string.Empty,
                PocDatabaseKinds.None, p.State, p.ActiveAtTicks, p.TemplateVersion, p.Origin, null) { Project = p.Project, Repo = p.Repo })
            .FirstOrDefaultAsync(ct);

    public async Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct)
    {
        if (await previews.EnsureAsync(pocId, ct) is { } id) await RecordAsync(id, state, templateVersion, ct);
    }

    public async Task RecordAsync(PreviewId id, string state, string? templateVersion, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        if (await Row(id).AsNoTracking().Select(p => new { p.State, p.Project }).FirstOrDefaultAsync(ct) is not { } old) return;
        var rows = Row(id).Where(p => p.State == old.State);
        var moved = templateVersion is null
            ? await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, state), ct)
            : await rows.ExecuteUpdateAsync(set => set.SetProperty(p => p.State, state).SetProperty(p => p.TemplateVersion, templateVersion), ct);
        if (moved == 1 && PocPreviewStates.HoldsSlot(old.State) && !PocPreviewStates.HoldsSlot(state)) await GiveBackAsync(old.Project, ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct)
    {
        if (await previews.EnsureAsync(pocId, ct) is { } id) await RecordRenderedAsync(id, rendered, ct);
    }

    public Task RecordRenderedAsync(PreviewId id, string rendered, CancellationToken ct) =>
        Row(id).ExecuteUpdateAsync(set => set.SetProperty(p => p.Rendered, rendered), ct);

    /// <summary>2026-12-07-77d3e: remembers the dashboard origin the workspace asked from; true when it changed.</summary>
    public async Task<bool> RememberOriginAsync(long pocId, string origin, CancellationToken ct) =>
        await previews.EnsureAsync(pocId, ct) is { } id && await RememberOriginAsync(id, origin, ct);

    public async Task<bool> RememberOriginAsync(PreviewId id, string origin, CancellationToken ct) =>
        await Row(id).Where(p => p.Origin == null || p.Origin != origin).ExecuteUpdateAsync(set => set.SetProperty(p => p.Origin, origin), ct) == 1;

    public async Task TouchAsync(long pocId, CancellationToken ct)
    {
        if (await previews.EnsureAsync(pocId, ct) is { } id) await TouchAsync(id, ct);
    }

    public Task TouchAsync(PreviewId id, CancellationToken ct) =>
        Row(id).ExecuteUpdateAsync(set => set.SetProperty(p => p.ActiveAtTicks, clock.GetUtcNow().UtcTicks), ct);

    /// <summary>The previews holding a slot (waking, awake, unsynced, failed) — what the sleeper looks at on every pass;
    /// 2026-12-20-7534j: a PoC's and a ticket branch's.</summary>
    public async Task<IReadOnlyList<PocPreviewHolder>> HoldersAsync(CancellationToken ct)
    {
        string?[] holding = [PocPreviewStates.Waking, PocPreviewStates.Syncing, PocPreviewStates.Awake, PocPreviewStates.Unsynced, PocPreviewStates.Failed];
        return await unitOfWork.Set<Preview>().AsNoTracking()
            .Where(p => ((p.Kind == PreviewKinds.Poc && p.PocId != null) || (p.Kind == PreviewKinds.Branch && p.Project != null)) && holding.Contains(p.State))
            .Select(p => new PocPreviewHolder(new PreviewId(p.Id), p.PocId, p.Project, p.State!, p.ActiveAtTicks, p.RunId))
            .ToListAsync(ct);
    }

    /// <summary>After the PoC's deployment was deleted: its preview went with it — no state, and its slot given back. A PoC
    /// with no row has nothing to forget.</summary>
    public async Task ForgetAsync(long pocId, CancellationToken ct)
    {
        var id = await unitOfWork.Set<Preview>().AsNoTracking().Where(p => p.PocId == pocId).Select(p => (long?)p.Id).FirstOrDefaultAsync(ct);
        if (id is { } held) await ForgetAsync(new PreviewId(held), ct);
    }

    public async Task ForgetAsync(PreviewId id, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        if (await Row(id).AsNoTracking().Select(p => new { p.State, p.Project }).FirstOrDefaultAsync(ct) is not { } old) return;
        var moved = await Row(id).Where(p => p.State == old.State).ExecuteUpdateAsync(set => set.SetProperty(p => p.State, (string?)null), ct);
        if (moved == 1 && PocPreviewStates.HoldsSlot(old.State)) await GiveBackAsync(old.Project, ct);
        await transaction.CommitAsync(ct);
    }

    /// <summary>2026-12-21-5fc2: a removed branch preview — forgotten first, so a slot it held is given back, then its row deleted.</summary>
    public async Task DeleteAsync(PreviewId id, CancellationToken ct)
    {
        await ForgetAsync(id, ct);
        await Row(id).ExecuteDeleteAsync(ct);
    }

    // A branch preview (a project on its row) holds its project's slot beside the installation's.
    private async Task GiveBackAsync(string? project, CancellationToken ct)
    {
        await slots.GiveBackAsync(ct);
        if (project is not null) await slots.GiveBackAsync(ct, project);
    }

    private IQueryable<Preview> Row(PreviewId id) => unitOfWork.Set<Preview>().Where(p => p.Id == id.Value);
}
