using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>
/// 2026-12-06-6e96a: each project's activity from ONE ticket list read over the scope, grouped by project. Needs-you,
/// running and open pull requests are counted as the ticket list counts them (<see cref="TicketCounts"/>); a ticket is
/// open in every bucket but done, closed, failed and pr-closed.
/// </summary>
public sealed class ProjectActivityReader(TicketListReader tickets, TicketCounts counts) : IProjectActivityReader
{
    private static readonly HashSet<string> Ended = new(StringComparer.Ordinal)
    {
        TicketBucket.Done, TicketBucket.Closed, TicketBucket.Failed, TicketBucket.PrClosed,
    };

    public async Task<IReadOnlyList<ProjectActivityView>> ReadAsync(ProjectScope scope, CancellationToken cancellationToken)
    {
        var all = await tickets.AllAsync(scope, cancellationToken);
        return Of([.. all.Runs.Select(t => t.Summary), .. all.NeverRun]);
    }

    /// <summary>The activity of each project these summaries name, ordered by project.</summary>
    public IReadOnlyList<ProjectActivityView> Of(IReadOnlyList<TicketSummaryView> summaries) =>
        [.. summaries.GroupBy(s => s.Project, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => Project(g.Key, [.. g]))];

    private ProjectActivityView Project(string project, IReadOnlyList<TicketSummaryView> summaries)
    {
        var counted = counts.Of(summaries, 0m, false);
        return new ProjectActivityView(project, counted.NeedsYou, counted.Running, counted.OpenPullRequests,
            summaries.Count(s => !Ended.Contains(s.Bucket)));
    }
}
