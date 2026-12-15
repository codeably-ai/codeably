using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-12-15-1de8d over HTTP: a maker downloads a revision's uploaded ZIP; a global reader who makes nothing is refused
/// 403; a purged upload answers 410 naming pocs.blocked_retention_days with the source commit's link; a branch revision
/// answers 409 with its commit's link.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocRevisionArchiveEndpointTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private const string Sha = "abc1234def5678abc1234def5678abc1234def56";
    private static readonly byte[] Zip = [0x50, 0x4b, 3, 4, 9];
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task ArchiveAsync_Maker_Zip()
    {
        var poc = await SeedAsync(PocRevisionSources.Upload, kept: true);

        var response = await ArchiveAsync(Ann, poc.Id);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/zip");
        response.Content.Headers.ContentDisposition!.FileName.Should().Contain($"{poc.Name}-r1.zip");
        (await response.Content.ReadAsByteArrayAsync()).Should().Equal(Zip);
    }

    [Fact]
    public async Task ArchiveAsync_GlobalReaderNotMaker_403()
    {
        var poc = await SeedAsync(PocRevisionSources.Upload, kept: true);

        var reader = await ArchiveAsync(ReadingOverrulers, poc.Id);
        var stranger = await ArchiveAsync(Bob, poc.Id);

        reader.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await reader.Content.ReadAsStringAsync()).Should().Contain("may hold a secret");
        stranger.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ArchiveAsync_PurgedUpload_410WithCommitUrl()
    {
        var poc = await SeedAsync(PocRevisionSources.Upload, kept: false);

        var response = await ArchiveAsync(Ann, poc.Id);

        response.StatusCode.Should().Be(HttpStatusCode.Gone);
        var body = await BodyAsync(response);
        body.GetProperty("reason").GetString().Should().Contain("pocs.blocked_retention_days");
        body.GetProperty("commitUrl").GetString().Should().Be($"https://github.com/example/poc-src/commit/{Sha}");
    }

    [Fact]
    public async Task ArchiveAsync_BranchRevision_CommitLink()
    {
        var poc = await SeedAsync(PocRevisionSources.Branch, kept: false);

        var response = await ArchiveAsync(Ann, poc.Id);

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        var body = await BodyAsync(response);
        body.GetProperty("reason").GetString().Should().Contain("published from the PoC's branch");
        body.GetProperty("commitUrl").GetString().Should().Be($"https://github.com/example/poc-src/commit/{Sha}");
    }

    private Task<HttpResponseMessage> ArchiveAsync(string group, long pocId) =>
        _client.CallAsync(group, HttpMethod.Get, $"/api/pocs/{pocId}/revisions/1/archive");

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    // Ann's PoC with revision 1 at Sha: an upload kept in the store or purged, or a branch revision naming no upload.
    private async Task<Poc> SeedAsync(string source, bool kept)
    {
        Poc poc = null!;
        await fixture.SeedAsync(async db =>
        {
            var row = PocRows.Poc("z" + Guid.NewGuid().ToString("N")[..8], "poc-ann");
            row.Owner = "ann-person";
            poc = await PocRows.AddAsync(db, row);
            var set = kept
                ? (await new ReferenceSetRepository(db).AddAsync("poc-upload:archive",
                    [new ReferenceFile { RelativePath = "a.zip", MediaType = "application/zip", Content = Zip }], default)).SetId
                : source == PocRevisionSources.Branch ? string.Empty : "purged";
            db.Add(new PocRevision
            {
                PocId = poc.Id, Number = 1, UploadSession = kept ? "poc-upload:archive" : string.Empty, UploadId = set, Actor = "ann-person",
                State = PocRevisionStates.Validated, CommitSha = Sha, Source = source,
            });
            await db.SaveChangesAsync();
        });
        return poc;
    }
}
