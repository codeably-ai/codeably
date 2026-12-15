using System.Net;
using System.Net.Http.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-12-15-1de8c over HTTP: an import whose upload a newer upload deleted after the revision was written answers 410
/// and takes back what it wrote — the revision, a revive (state and title) and an inserted PoC row; nothing is queued.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocUploadClaimEndpointTests(PocUploadRaceFixture fixture) : IClassFixture<PocUploadRaceFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task ReplaceAsync_UploadReplacedAfterRevision_UndoesAnd410()
    {
        var poc = await SeedAsync("gone-app", PocStates.Ready);
        var queued = fixture.Queued.Count;
        var replace = await VanishingUploadAsync();

        var replaced = await _client.StartAsync(Ann, replace, new { choice = "replace", pocId = poc.Id, confirmed = true });
        var created = await _client.StartAsync(Ann, await VanishingUploadAsync(), new { choice = "new", title = "Never made", address = "never-made" });

        replaced.StatusCode.Should().Be(HttpStatusCode.Gone);
        (await replaced.Content.ReadAsStringAsync()).Should().Contain("replaced by a newer upload").And.Contain(replace);
        created.StatusCode.Should().Be(HttpStatusCode.Gone);
        (await _client.ReadAsync(db => db.Set<PocRevision>().CountAsync(r => r.PocId == poc.Id))).Should().Be(0);
        (await _client.ReadAsync(db => db.Set<Poc>().CountAsync(p => p.Address == "never-made"))).Should().Be(0);
        fixture.Queued.Should().HaveCount(queued, "nothing is queued for a gone upload");
    }

    [Fact]
    public async Task ReplaceAsync_UndoRevive_RestoresStateAndTitle()
    {
        var page = await SeedAsync("undo-page", PocStates.Refused);
        var address = await SeedAsync("undo-address", PocStates.Refused);

        var fixedZip = await _client.StartAsync(Ann, await VanishingUploadAsync(), new { choice = "replace", pocId = page.Id, confirmed = true });
        var again = await _client.StartAsync(Ann, await VanishingUploadAsync(), new { choice = "new", title = "Another title", address = "undo-address" });

        fixedZip.StatusCode.Should().Be(HttpStatusCode.Gone);
        again.StatusCode.Should().Be(HttpStatusCode.Gone);
        var rows = await _client.ReadAsync(db => db.Set<Poc>().AsNoTracking().Where(p => p.Id == page.Id || p.Id == address.Id).ToListAsync());
        rows.Select(p => (p.State, p.Title)).Should().BeEquivalentTo([(PocStates.Refused, "undo-page"), (PocStates.Refused, "undo-address")]);
    }

    // A lost run gate releases the claim, so the same upload, started again once the gate is free, imports.
    [Fact]
    public async Task Start_ALostRunGate_ReleasesTheClaim_TheSameUploadImportsLater()
    {
        var poc = await SeedAsync("gate-app", PocStates.Importing);
        var first = await _client.UploadIdAsync(Ann, PocZips.App());
        var running = await (await _client.StartAsync(Ann, first, new { choice = "replace", pocId = poc.Id }))
            .Content.ReadFromJsonAsync<PocImportClient.StartAnswer>();
        var second = await _client.UploadIdAsync(Ann, PocZips.App());

        var held = await _client.StartAsync(Ann, second, new { choice = "replace", pocId = poc.Id });
        await _client.ReadAsync(async db =>
        {
            var run = await db.Runs.SingleAsync(r => r.Id == running!.RunId);
            (run.Status, run.FinishedAt) = (AgentSmith.Contracts.Runs.RunStatuses.Success, DateTimeOffset.UtcNow);
            return await db.SaveChangesAsync();
        });
        var later = await _client.StartAsync(Ann, second, new { choice = "replace", pocId = poc.Id, confirmed = true });

        held.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await _client.ReadAsync(db => db.Set<ReferenceFile>().AsNoTracking().Where(f => f.SetId == second).Select(f => f.ClaimedByRevisionId).SingleAsync()))
            .Should().NotBeNull("the later import claimed it");
        later.StatusCode.Should().Be(HttpStatusCode.Created, await later.Content.ReadAsStringAsync());
    }

    private async Task<string> VanishingUploadAsync()
    {
        var upload = await _client.UploadIdAsync(Ann, PocZips.App());
        fixture.Vanishing[upload] = true;
        return upload;
    }

    private Task<Poc> SeedAsync(string name, string state) => _client.ReadAsync(async db =>
    {
        var poc = PocRows.Poc(name, "poc-ann");
        (poc.Owner, poc.State) = ("ann-person", state);
        return await PocRows.AddAsync(db, poc);
    });
}
