using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using AgentSmith.Server.Models;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-12-07-77d3a: GET /api/pocs/template-app needs pocs.read and answers the template app as a ZIP whose
/// one top folder holds the Dockerfile; the list names the template's version.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocTemplateAppRouteTests(PocsAuthorityFixture fixture) : IClassFixture<PocsAuthorityFixture>
{
    private const string Route = "/api/pocs/template-app";

    [Fact]
    public async Task TemplateApp_WithoutPocsRead_IsForbidden()
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(Readers, Route));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task TemplateApp_APocMaker_GetsAZipWithTheDockerfileAtItsRoot()
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(Ann, Route));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/zip");
        response.Content.Headers.ContentDisposition!.FileName.Should().StartWith("poc-app-");
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync(), ZipArchiveMode.Read);
        zip.Entries.Select(e => e.FullName).Should().Contain(["poc-app/Dockerfile", "poc-app/DESIGN.md", "poc-app/package-lock.json"]);
    }

    [Fact]
    public async Task List_NamesTheTemplateVersion()
    {
        var response = await fixture.Server.Client.SendAsync(fixture.As(Ann, "/api/pocs"));

        (await response.Content.ReadFromJsonAsync<PocListAnswer>())!.TemplateVersion.Should().MatchRegex(@"^\d+\.\d+\.\d+$");
    }
}
