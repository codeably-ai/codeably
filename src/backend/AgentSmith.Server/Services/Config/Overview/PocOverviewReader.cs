using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Services.Pocs;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>
/// 2026-12-06-6e96a: the PoCs <see cref="PocListReader"/> lists for the caller, each with its running revision's rollout
/// and its latest revision's scan (<see cref="PocRepository.LatestScansAsync"/>). Null while pocs.enabled is off.
/// </summary>
internal sealed class PocOverviewReader(PocListReader list, PocRepository pocs, PocsGate gate, TicketProjects projects)
    : IPocOverviewReader
{
    public async Task<IReadOnlyList<PocOverviewView>?> ReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken)
    {
        if (!gate.Enabled(projects.Config())) return null;
        var rows = (await list.ReadAsync(user, cancellationToken)).Pocs;
        var ids = rows.Select(p => p.Id).ToList();
        var scans = await pocs.LatestScansAsync(ids, cancellationToken);
        var rollouts = await pocs.RunningRolloutsAsync(ids, cancellationToken);
        return [.. rows.Select(p => View(p, rollouts.GetValueOrDefault(p.Id), scans.GetValueOrDefault(p.Id)))];
    }

    private static PocOverviewView View(PocListItem poc, PocRunningRollout? rollout, PocLatestScan? scan) => new(
        poc.Id, poc.Name, poc.Target, string.IsNullOrEmpty(poc.Project) ? null : poc.Project, poc.State,
        rollout?.RolloutState, poc.Lifetime?.DaysLeft, poc.Lifetime?.Expired ?? false, scan?.Blocked, scan?.Blocks);
}
