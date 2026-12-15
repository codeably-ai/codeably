using System.Net;
using System.Net.Http.Json;
using AgentSmith.Server.Services.Sketches;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Sketches;

/// <summary>2026-12-14-666cb: the Sketches page's two doors — Work it out lists the caller's own conversations' sketches,
/// the PoC door the PoC conversations the caller may read; each tile carries its tags.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class SketchLibraryTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private readonly PocImportClient _client = new(fixture);
    private readonly SketchSeed _seed = new(fixture);

    [Fact]
    public async Task WorkItOutDoor_ListsTheCallersOwnSketches_NotAnotherOwnersNorAPocOne()
    {
        var own = await _seed.WorkItOutAsync("lib-own", "operators-person", ratified: true);
        var other = await _seed.WorkItOutAsync("lib-other", "admins-person");
        var poc = await _seed.PocAsync("lib-poc");
        await _client.CallAsync(Operators, HttpMethod.Post, $"/api/spec-dialog/conversations/{own}/mocks/{SketchSeed.Key}/1/shares");

        var tiles = await TilesAsync(Operators, "/api/sketches");

        tiles.Select(t => t.SessionId).Should().Contain(own).And.NotContain([other, poc]);
        var tile = tiles.Single(t => t.SessionId == own);
        tile.Should().BeEquivalentTo(new
        {
            Origin = SketchTile.WorkItOut, Key = SketchSeed.Key, Version = 1, HasShot = true, Subject = "lib-own sign-in page",
            Author = "operators-person", OpenDialogId = "lib-own", Ratified = true, Shared = true, BuiltAsPoc = false,
        });
    }

    [Fact]
    public async Task PocDoor_ListsWhatTheCallerMayRead_WithBuiltAsPoc()
    {
        var shared = await _seed.PocAsync("lib-poc-shared", withCoMaker: true, ratified: true);
        var annOnly = await _seed.PocAsync("lib-poc-ann");
        var design = await _seed.WorkItOutAsync("lib-poc-design", "bob-person");

        var bobs = await TilesAsync(Bob, "/api/pocs/sketches");

        bobs.Select(t => t.SessionId).Should().Contain(shared).And.NotContain([annOnly, design]);
        bobs.Single(t => t.SessionId == shared).Should().BeEquivalentTo(new
        {
            Origin = SketchTile.Poc, Author = "ann-person", Ratified = true, Shared = false, BuiltAsPoc = true,
        });
        (await TilesAsync(Ann, "/api/pocs/sketches")).Select(t => t.SessionId).Should().Contain([shared, annOnly]);
        (await _client.CallAsync(Ann, HttpMethod.Get, "/api/sketches")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden, "a PoC maker holds no dialog.write");
    }

    private async Task<List<SketchTile>> TilesAsync(string group, string path)
    {
        var response = await _client.CallAsync(group, HttpMethod.Get, path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<SketchTile>>())!;
    }
}
