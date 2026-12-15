using System.Net;
using System.Net.Http.Json;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Runs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Publish;

/// <summary>
/// 2026-12-07-77d3c over HTTP on an enforcing server: Publish writes the PoC's next revision from a commit on its branch —
/// numbered after the uploaded ones, its source 'branch' — and queues poc-publish; another person's PoC is an empty 404; a
/// run under way or the commit the PoC already runs answers 409; a malformed sha or another address answers 400.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocPublishEndpointTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private const string Running = "abc1234def5678abc1234def5678abc1234def56";
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task Publish_ACommitOnTheBranch_WritesTheNextBranchRevision_AndQueuesPocPublish()
    {
        var poc = await SeedAsync();

        var response = await PublishAsync(Ann, poc.Id, new { commit = "FEED123" });

        response.StatusCode.Should().Be(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var answer = (await response.Content.ReadFromJsonAsync<PocImportClient.StartAnswer>())!;
        (answer.PocId, answer.Revision).Should().Be((poc.Id, 2));
        var queued = fixture.Queued.Single(q => q.RunId == answer.RunId);
        queued.PipelineName.Should().Be(PipelinePresets.PocPublishName);
        queued.Context![ContextKeys.PocRevision].ToString().Should().Be("2");
        var row = await _client.ReadAsync(db => db.Set<PocRevision>().AsNoTracking().SingleAsync(r => r.PocId == poc.Id && r.Number == 2));
        (row.Source, row.CommitSha, row.RunId).Should().Be((PocRevisionSources.Branch, "feed123", answer.RunId));
    }

    [Fact]
    public async Task Publish_AnotherPersonsPoc_IsAnEmpty404()
    {
        var poc = await SeedAsync();

        var response = await PublishAsync(Bob, poc.Id, new { });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Publish_TheRunningCommitOrARunUnderWay_Is409_AndWritesNoRevision()
    {
        var same = await SeedAsync();
        var busy = await SeedAsync(runUnderWay: true);

        var unchanged = await PublishAsync(Ann, same.Id, new { commit = Running[..10] });
        var underWay = await PublishAsync(Ann, busy.Id, new { commit = "feed123" });

        unchanged.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await unchanged.Content.ReadAsStringAsync()).Should().Contain("nothing changed");
        underWay.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await RevisionsAsync(same.Id)).Should().Be(1);
        (await RevisionsAsync(busy.Id)).Should().Be(1);
    }

    [Theory]
    [InlineData("not-a-sha", null, "not a commit sha")]
    [InlineData("feed123", "elsewhere", "keeps that address")]
    public async Task Publish_AMalformedShaOrAnotherAddress_Is400(string commit, string? address, string said)
    {
        var poc = await SeedAsync();

        var response = await PublishAsync(Ann, poc.Id, new { commit, address });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain(said);
    }

    // 2026-12-15-1de8b characterisation: a refused PoC is not published from its branch.
    [Fact]
    public async Task Publish_ARefusedPoc_Is409NotLive()
    {
        var poc = await SeedAsync();
        await RefuseAsync(poc.Id);

        var response = await PublishAsync(Ann, poc.Id, new { commit = "FEED123" });

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync()).Should().Contain("is refused; import the ZIP as a new PoC instead");
        (await RevisionsAsync(poc.Id)).Should().Be(1);
    }

    private Task<int> RevisionsAsync(long pocId) =>
        _client.ReadAsync(db => db.Set<PocRevision>().CountAsync(r => r.PocId == pocId));

    private Task<HttpResponseMessage> PublishAsync(string group, long pocId, object body) =>
        _client.CallAsync(group, HttpMethod.Post, $"/api/pocs/{pocId}/publish", body);

    // A ready PoC running revision 1, an upload committed at Running; with a run under way, its last run is still running.
    private async Task<Poc> SeedAsync(bool runUnderWay = false)
    {
        Poc poc = null!;
        await fixture.SeedAsync(async db =>
        {
            var row = PocRows.Poc("p" + Guid.NewGuid().ToString("N")[..8], "poc-ann");
            row.Owner = "ann-person";
            if (runUnderWay)
            {
                row.LastRunId = $"run-{row.Name}";
                db.Add(new Run
                {
                    Id = row.LastRunId, Project = "poc-ann", Pipeline = PipelinePresets.PocDeployName, TicketId = "",
                    Status = RunStatuses.Running, StartedAt = DateTimeOffset.UtcNow,
                });
            }
            poc = await PocRows.AddAsync(db, row);
            db.Add(new PocRevision
            {
                PocId = poc.Id, Number = 1, UploadSession = "poc-upload:publish", UploadId = "u", Actor = "ann-person",
                State = PocRevisionStates.Validated, CommitSha = Running, Source = PocRevisionSources.Upload,
            });
            await db.SaveChangesAsync();
        });
        return poc;
    }

    // 2026-12-15-1de8b: the PoC's state set to refused, nothing else changed.
    private Task RefuseAsync(long pocId) => fixture.SeedAsync(db => db.Set<Poc>().Where(p => p.Id == pocId)
        .ExecuteUpdateAsync(set => set.SetProperty(p => p.State, PocStates.Refused)));
}
