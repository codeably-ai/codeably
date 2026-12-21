using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;
using PreviewRow = AgentSmith.Infrastructure.Persistence.Entities.Preview;

namespace AgentSmith.Tests.Previews;

/// <summary>
/// 2026-12-20-7534j, over HTTP on an enforcing server: a ticket's branch preview is read and woken on runs.read in the
/// ticket's project; elsewhere, and with PoCs switched off, the empty 404. A branch its host does not hold is refused, named.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class TicketPreviewEndpointsTests(TicketPreviewFixture fixture) : IClassFixture<TicketPreviewFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task NoRunsReadOrPocsOff_404()
    {
        (await _client.CallAsync(Readers, HttpMethod.Get, Path("7"))).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _client.CallAsync(Ann, HttpMethod.Get, Path("7"))).StatusCode.Should().Be(HttpStatusCode.NotFound, "ann reads runs in poc-ann only");
        (await _client.CallAsync(Ann, HttpMethod.Post, Path("7") + "/wake")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        fixture.Pocs.Enabled = false;
        try
        {
            (await _client.CallAsync(Readers, HttpMethod.Get, Path("7"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        finally
        {
            fixture.Pocs.Enabled = true;
        }
    }

    [Fact]
    public async Task BranchMissing_Refused()
    {
        var answer = await _client.CallAsync(Readers, HttpMethod.Post, Path("missing") + "/wake");

        answer.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await answer.Content.ReadAsStringAsync()).Should().Contain(TicketPreviewFixture.MissingBranch).And.Contain("web-src");
        (await _client.ReadAsync(db => db.Set<PreviewRow>().AnyAsync(p => p.Ticket == "missing"))).Should().BeFalse();
    }

    [Fact]
    public async Task Wake_CreatesTheBranchRow_AndQueuesTheWakeWithAPreviewIdSeed()
    {
        var answer = await _client.CallAsync(Readers, HttpMethod.Post, Path("8") + "/wake");

        answer.StatusCode.Should().Be(HttpStatusCode.Accepted, await answer.Content.ReadAsStringAsync());
        var json = JsonDocument.Parse(await answer.Content.ReadAsStringAsync()).RootElement;
        json.GetProperty("branch").GetString().Should().Be("codeably/8");
        var row = await _client.ReadAsync(db => db.Set<PreviewRow>().AsNoTracking().SingleAsync(p => p.Project == "web" && p.Ticket == "8"));
        (row.Kind, row.Key, row.Repo, row.Target, row.State).Should().Be(("branch", "web-8", "web-src", "main", PocPreviewStates.Waking));
        lock (fixture.Queued)
            fixture.Queued.Should().ContainSingle(q => q.Context != null && q.Context.ContainsKey(ContextKeys.PreviewId)
                && q.Context[ContextKeys.PreviewId].ToString() == row.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)
                && q.PipelineName == PipelinePresets.PocPreviewWakeName && q.ProjectName == "web");
    }

    private static string Path(string ticket) => $"/api/tickets/{TicketPreviewFixture.Project}/{ticket}/preview";
}
