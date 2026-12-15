using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cf: the delivery chips' counts — one grouped count over the window's ticket runs in the caller's
/// projects, the search applied and no ceiling, so a count stays whole when the row read is truncated; the PoC runs,
/// few, one row each. The chips' own selections are applied in memory, each dimension with the others'.
/// </summary>
public sealed class DeliveryFacetRepository(IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<DeliveryFacetRow>> TicketRunsAsync(
        ProjectScope scope, string fromId, string toId, string? search, CancellationToken ct) =>
        await TicketRunGroups(scope, fromId, toId, search).ToListAsync(ct);

    /// <summary>The grouped count as a query — the provider tests read its SQL.</summary>
    public IQueryable<DeliveryFacetRow> TicketRunGroups(ProjectScope scope, string fromId, string toId, string? search) =>
        from run in Runs().TicketRunsInWindow(scope, fromId, toId).Matching(Repos(), search)
        join attempt in unitOfWork.Set<RunAttempt>().AsNoTracking() on run.Id equals attempt.RunId into causes
        from attempt in causes.DefaultIfEmpty()
        group run by new
        {
            run.Pipeline, run.Project, run.Status, run.EndKind, IsFinished = run.FinishedAt != null,
            // An empty column names no starter, as DeliveryStartedBy reads the rows.
            Starter = attempt != null && attempt.CauseActor != null && attempt.CauseActor != "" ? attempt.CauseActor
                : attempt != null && attempt.CauseChannel != null && attempt.CauseChannel != "" ? attempt.CauseChannel
                : run.Trigger != "" ? run.Trigger : null,
        } into g
        select new DeliveryFacetRow(
            null, g.Key.Pipeline, g.Key.Project, g.Key.Status, g.Key.EndKind, g.Key.IsFinished, g.Key.Starter, g.Count());

    public async Task<IReadOnlyList<DeliveryFacetRow>> PocRunsAsync(
        IReadOnlyCollection<string> ids, string fromId, string toId, string? search, IReadOnlyCollection<string> passing,
        CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        return await (
                from run in Runs().PocRunsInWindow(ids, fromId, toId).Matching(Repos(), search, passing)
                join attempt in unitOfWork.Set<RunAttempt>().AsNoTracking() on run.Id equals attempt.RunId into causes
                from attempt in causes.DefaultIfEmpty()
                select new DeliveryFacetRow(
                    run.Id, run.Pipeline, run.Project, run.Status, run.EndKind, run.FinishedAt != null,
                    attempt != null && attempt.CauseActor != null && attempt.CauseActor != "" ? attempt.CauseActor
                    : attempt != null && attempt.CauseChannel != null && attempt.CauseChannel != "" ? attempt.CauseChannel
                    : run.Trigger != "" ? run.Trigger : null, 1))
            .ToListAsync(ct);
    }

    private IQueryable<Run> Runs() => unitOfWork.Set<Run>().AsNoTracking();

    private IQueryable<RunRepo> Repos() => unitOfWork.Set<RunRepo>().AsNoTracking();
}
