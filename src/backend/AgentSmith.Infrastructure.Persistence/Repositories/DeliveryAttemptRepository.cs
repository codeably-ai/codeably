using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-10-25-0099b: the ticket attempts of a window in the caller's projects, newest first and bounded by a
/// stated ceiling; each with the channel its RunAttempt row recorded, through a left join, because a run that
/// died before it fetched its ticket has no such row.
/// <para>2026-10-26-7000c: the window's spec derivations in the same shape, scoped and bounded alike.</para>
/// <para>2026-12-14-666cf: every read takes the page's search before the ceiling, and carries the pipeline, the
/// attempt row's actor and the run's trigger; the PoC runs are read by id in the same shape.</para>
/// </summary>
public sealed class DeliveryAttemptRepository(IUnitOfWork unitOfWork)
{
    public Task<DeliveryAttemptRead> ReadAsync(
        ProjectScope scope, string fromId, string toId, string? search, int ceiling, CancellationToken ct) =>
        BoundedAsync(Runs().InWindow(scope, fromId, toId).Matching(Repos(), search), ceiling, ct);

    public Task<DeliveryAttemptRead> DerivationsAsync(
        ProjectScope scope, string fromId, string toId, string? search, int ceiling, CancellationToken ct) =>
        BoundedAsync(Runs().DerivationsInWindow(scope, fromId, toId).Matching(Repos(), search), ceiling, ct);

    /// <summary>2026-12-14-666cf: the PoC runs among these ids; <paramref name="passing"/> are the runs of a PoC whose
    /// title or name matched the search.</summary>
    public Task<DeliveryAttemptRead> PocRunsAsync(
        IReadOnlyCollection<string> ids, string fromId, string toId, string? search, IReadOnlyCollection<string> passing,
        int ceiling, CancellationToken ct) =>
        ids.Count == 0
            ? Task.FromResult(new DeliveryAttemptRead([], false))
            : BoundedAsync(Runs().PocRunsInWindow(ids, fromId, toId).Matching(Repos(), search, passing), ceiling, ct);

    private async Task<DeliveryAttemptRead> BoundedAsync(IQueryable<Run> runs, int ceiling, CancellationToken ct)
    {
        var rows = await (
                from run in runs
                join attempt in unitOfWork.Set<RunAttempt>().AsNoTracking() on run.Id equals attempt.RunId into causes
                from attempt in causes.DefaultIfEmpty()
                orderby run.Id descending
                select new DeliveryAttemptRow(
                    run.Id, run.Project, run.TicketId, run.TicketTitle, run.Status, run.EndKind, run.StartedAt,
                    run.FinishedAt, run.DurationSeconds, run.CostTotalUsd, attempt == null ? null : attempt.CauseChannel,
                    run.Pipeline, attempt == null ? null : attempt.CauseActor, run.Trigger))
            .Take(ceiling + 1)
            .ToListAsync(ct);
        return new DeliveryAttemptRead([.. rows.Take(ceiling)], rows.Count > ceiling);
    }

    private IQueryable<Run> Runs() => unitOfWork.Set<Run>().AsNoTracking();

    private IQueryable<RunRepo> Repos() => unitOfWork.Set<RunRepo>().AsNoTracking();
}
