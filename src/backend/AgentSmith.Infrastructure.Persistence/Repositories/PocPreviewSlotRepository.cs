using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3e: the installation's awake counter (PocPreviewSlots, one row). <see cref="TakeAsync"/> is one
/// UPDATE … SET Awake = Awake + 1 WHERE Awake &lt; @max — one row changed is a slot on every provider, so two wakes at
/// max − 1 let exactly one through; null bounds nothing. <see cref="GiveBackAsync"/> never goes below zero;
/// <see cref="SetAsync"/> is the sleeper's recount, a compare-and-swap on the count it read first. The row is not seeded (a data archive is written into an empty
/// database only): <see cref="EnsureAsync"/> creates it before a claim's transaction, and the recount creates it too.
/// 2026-12-20-7534j: every member takes a project, which addresses that project's counter row of ticket branch previews
/// instead; a project row is created with the next free id, a lost insert being the row existing.
/// </summary>
public sealed class PocPreviewSlotRepository(IUnitOfWork unitOfWork, ILogger<PocPreviewSlotRepository>? logger = null)
{
    public async Task<bool> TakeAsync(int? max, CancellationToken ct, string? project = null)
    {
        var slots = Counter(project);
        if (max is { } bound) slots = slots.Where(s => s.Awake < bound);
        return await slots.ExecuteUpdateAsync(set => set.SetProperty(s => s.Awake, s => s.Awake + 1), ct) == 1;
    }

    public Task GiveBackAsync(CancellationToken ct, string? project = null) =>
        Counter(project).Where(s => s.Awake > 0).ExecuteUpdateAsync(set => set.SetProperty(s => s.Awake, s => s.Awake - 1), ct);

    /// <summary>Writes the recount <paramref name="awake"/> only while the counter still holds <paramref name="before"/> — one
    /// UPDATE … WHERE Awake = @before, so a take or give-back between the read and the write is never overwritten. True when
    /// it was written.</summary>
    public async Task<bool> SetAsync(int before, int awake, CancellationToken ct, string? project = null)
    {
        await EnsureAsync(ct, project);
        return await Counter(project).Where(s => s.Awake == before).ExecuteUpdateAsync(set => set.SetProperty(s => s.Awake, awake), ct) == 1;
    }

    /// <summary>Creates the counter row at 0 when it is missing; a second creator losing the race is the row existing.</summary>
    public async Task EnsureAsync(CancellationToken ct, string? project = null)
    {
        var set = unitOfWork.Set<PocPreviewSlot>();
        for (var attempt = 0; attempt < 3; attempt++) // not a limit: a project row's id lost to a concurrent insert is taken again
        {
            if (await Counter(project).AsNoTracking().AnyAsync(ct)) return;
            var id = project is null ? PocPreviewSlot.TheRow : Math.Max(PocPreviewSlot.TheRow, await set.MaxAsync(s => (int?)s.Id, ct) ?? 0) + 1;
            var row = set.Add(new PocPreviewSlot { Id = id, Awake = 0, Project = project });
            try
            {
                await unitOfWork.SaveChangesAsync(ct);
                return;
            }
            catch (DbUpdateException ex)
            {
                // another wake or the sleeper created it (or took that id) between the read and the insert; checked again above
                logger?.LogDebug(ex, "The preview counter row of {Project} was not inserted; another writer may have created it", project ?? "the installation");
                if (attempt == 2 && !await Counter(project).AsNoTracking().AnyAsync(ct)) throw;
            }
            finally
            {
                row.State = EntityState.Detached;
            }
        }
    }

    public Task<int> AwakeAsync(CancellationToken ct, string? project = null) =>
        Counter(project).AsNoTracking().Select(s => s.Awake).FirstOrDefaultAsync(ct);

    /// <summary>2026-12-20-7534j: every project counter row's count, for the sleeper's recount.</summary>
    public async Task<IReadOnlyDictionary<string, int>> ProjectsAsync(CancellationToken ct) =>
        await unitOfWork.Set<PocPreviewSlot>().AsNoTracking().Where(s => s.Project != null)
            .ToDictionaryAsync(s => s.Project!, s => s.Awake, StringComparer.Ordinal, ct);

    private IQueryable<PocPreviewSlot> Counter(string? project) => project is null
        ? unitOfWork.Set<PocPreviewSlot>().Where(s => s.Id == PocPreviewSlot.TheRow)
        : unitOfWork.Set<PocPreviewSlot>().Where(s => s.Project == project);
}
