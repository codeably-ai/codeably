using AgentSmith.Contracts.Commands;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cf: what the delivery page's time split is read from, for the runs it kept — each run's step sums
/// (the PoC host-pipeline build, GitOps commit and rollout follow apart: CI &amp; deploy) and its launches. A command
/// name may carry a ':param' suffix.
/// </summary>
public sealed class DeliveryTimeRepository(IUnitOfWork unitOfWork)
{
    private const string Build = CommandNames.PocPipelineBuild;
    private const string Commit = CommandNames.GitOpsCommit;
    private const string Follow = CommandNames.PocRolloutFollow;

    public async Task<IReadOnlyList<DeliveryStepSum>> StepSumsAsync(IReadOnlyCollection<string> runIds, CancellationToken ct) =>
        runIds.Count == 0 ? [] : await StepSums(runIds).ToListAsync(ct);

    /// <summary>The step sums as a query — the provider tests read its SQL.</summary>
    public IQueryable<DeliveryStepSum> StepSums(IReadOnlyCollection<string> runIds)
    {
        string[] ids = [.. runIds];
        return unitOfWork.Set<RunStep>().AsNoTracking()
            .Where(s => ids.Contains(s.RunId))
            .GroupBy(s => new
            {
                s.RunId,
                IsCiDeploy = s.CommandName != null && (s.CommandName == Build || s.CommandName.StartsWith(Build + ":")
                    || s.CommandName == Commit || s.CommandName.StartsWith(Commit + ":")
                    || s.CommandName == Follow || s.CommandName.StartsWith(Follow + ":")),
            })
            .Select(g => new DeliveryStepSum(g.Key.RunId, g.Key.IsCiDeploy, g.Sum(s => s.DurationSeconds ?? 0),
                g.Sum(s => s.LlmMs), g.Sum(s => s.SandboxMs)));
    }

    public async Task<IReadOnlyList<DeliverySegmentRow>> SegmentsAsync(IReadOnlyCollection<string> runIds, CancellationToken ct)
    {
        if (runIds.Count == 0) return [];
        string[] ids = [.. runIds];
        return await unitOfWork.Set<RunSegment>().AsNoTracking()
            .Where(s => ids.Contains(s.RunId))
            .Select(s => new DeliverySegmentRow(s.RunId, s.StartedAt, s.EndedAt, s.EndStatus))
            .ToListAsync(ct);
    }
}
