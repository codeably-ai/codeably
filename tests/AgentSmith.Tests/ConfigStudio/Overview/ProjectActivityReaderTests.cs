using AgentSmith.Application.Services.Holds;
using AgentSmith.Contracts.Reviews;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Server.Models;
using AgentSmith.Server.Models.ConfigOverview;
using AgentSmith.Server.Services.Config.Overview;
using AgentSmith.Server.Services.Tickets;
using AgentSmith.Tests.Tickets;
using FluentAssertions;
using static AgentSmith.Tests.Tickets.TicketStoreHarness;

namespace AgentSmith.Tests.ConfigStudio.Overview;

/// <summary>
/// 2026-12-06-6e96a: a project's activity — a person's holds, running attempts and open pull requests counted as the ticket
/// list counts them, and every ticket open but the done, closed, failed and pr-closed ones — from one list read.
/// </summary>
public sealed class ProjectActivityReaderTests : IDisposable
{
    private readonly TicketStoreHarness _h = new();

    public void Dispose() => _h.Dispose();

    [Fact]
    public void ProjectActivity_Of_CountsPerProjectAndOpenLeavesEndedBucketsOut()
    {
        var hold = new TicketHold(TicketHoldAddressees.Merge, "merge_now", null, T);
        var summaries = new[]
        {
            Summary("beta", "1", TicketBucket.Working, "running"),
            Summary("alpha", "1", TicketBucket.NeedsYou, "success") with { Hold = hold, PullRequests = [Pr(PrReviewStates.Open)] },
            Summary("alpha", "2", TicketBucket.Done, "success") with { PullRequests = [Pr(PrReviewStates.Merged)] },
            Summary("alpha", "3", TicketBucket.Closed, "success"),
            Summary("alpha", "4", TicketBucket.Failed, "failed"),
            Summary("alpha", "5", TicketBucket.PrClosed, "success"),
            Summary("alpha", "6", TicketBucket.Filed, "filed"),
        };

        var activity = Reader().Of(summaries);

        activity.Should().Equal(new ProjectActivityView("alpha", 1, 0, 1, 2), new ProjectActivityView("beta", 0, 1, 0, 1));
    }

    [Fact]
    public async Task ProjectActivity_ReadAsync_ReadsTheTicketListOfTheScope()
    {
        await _h.AddAsync(Run("2026-10-13T09-00-00-0001", ticket: "42", status: "running"), Step("2026-10-13T09-00-00-0001"));

        var activity = await Reader().ReadAsync(ProjectScope.Everything, CancellationToken.None);

        activity.Should().ContainSingle().Which.Should().Match<ProjectActivityView>(a => a.Project == "alpha" && a.OpenTickets == 1);
        (await Reader().ReadAsync(ProjectScope.Of(["beta"]), CancellationToken.None)).Should().BeEmpty();
    }

    private ProjectActivityReader Reader() => new(_h.List, new TicketCounts(TimeProvider.System));

    private static TicketSummaryView Summary(string project, string ticket, string bucket, string status) => new(
        project, ticket, null, null, null, bucket, null, T, 1, 0m, $"run-{project}-{ticket}", status, null, null, null, 0, 0, [], []);

    private static TicketPullRequestView Pr(string state) => new("1", "https://host/pr/1", "api", state, "none", null, null, null, null);
}
