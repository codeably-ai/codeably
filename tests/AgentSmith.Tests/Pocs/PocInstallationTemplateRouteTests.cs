using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Pocs.Templates;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-12-09-06d8: the installation's own PoC template — uploaded and deleted with config.write, listed with
/// config.read, downloaded with pocs.read; a ZIP without a root Dockerfile is refused; codeably's template stops being
/// offered only when an upload exists and pocs.template.offer_codeably is off.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocInstallationTemplateRouteTests(PocsAuthorityFixture fixture) : IClassFixture<PocsAuthorityFixture>, IAsyncLifetime
{
    private const string Settings = "/api/config/pocs/installation-template";
    private const string Download = "/api/pocs/installation-template";

    public async Task InitializeAsync()
    {
        fixture.Pocs.Template.OfferCodeably = true;
        foreach (var version in await VersionsAsync()) await SendAsync(Admins, HttpMethod.Delete, $"{Settings}/{version.Id}");
    }

    public Task DisposeAsync()
    {
        fixture.Pocs.Template.OfferCodeably = true;
        return Task.CompletedTask;
    }

    [Fact]
    public async Task Upload_WithoutConfigWrite_IsForbidden()
    {
        var response = await UploadAsync(Ann, PocZips.App());

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Upload_AZipWithoutARootDockerfile_IsRefusedAndNothingIsStored()
    {
        var response = await UploadAsync(Admins, PocZips.Zip(("app/app.py", PocZips.Text("print('hi')\n"))));

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).Should().StartWith("This ZIP can't be a PoC template:").And.Contain("Dockerfile");
        (await VersionsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Upload_AnAdmittedZip_IsTheNewestVersion_AndDownloadsUnderOneTopFolder()
    {
        (await UploadAsync(Admins, PocZips.App(), "first.zip")).StatusCode.Should().Be(HttpStatusCode.Created);
        (await UploadAsync(Admins, PocZips.App(("app/extra.txt", PocZips.Text("x"))), "second.zip")).StatusCode.Should().Be(HttpStatusCode.Created);

        (await VersionsAsync()).Select(v => v.FileName).Should().Equal("second.zip", "first.zip");
        var response = await SendAsync(Ann, HttpMethod.Get, Download);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.FileName.Should().Be("second.zip");
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync(), ZipArchiveMode.Read);
        zip.Entries.Select(e => e.FullName).Should().BeEquivalentTo("poc-app/Dockerfile", "poc-app/app.py", "poc-app/extra.txt");
    }

    [Fact]
    public async Task Download_NothingUploaded_Is404_AndWithoutPocsReadIsForbidden()
    {
        (await SendAsync(Ann, HttpMethod.Get, Download)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SendAsync(Readers, HttpMethod.Get, Download)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Versions_NeedConfigRead_AndDeleteNeedsConfigWrite()
    {
        (await UploadAsync(Admins, PocZips.App())).StatusCode.Should().Be(HttpStatusCode.Created);
        var id = (await VersionsAsync()).Single().Id;

        (await SendAsync(Ann, HttpMethod.Get, Settings)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(Readers, HttpMethod.Delete, $"{Settings}/{id}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SendAsync(Admins, HttpMethod.Delete, $"{Settings}/{id}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SendAsync(Admins, HttpMethod.Delete, $"{Settings}/{id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await VersionsAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task OfferCodeablyOff_WithoutAnUpload_StillOffersCodeablysTemplate()
    {
        fixture.Pocs.Template.OfferCodeably = false;

        (await SendAsync(Ann, HttpMethod.Get, "/api/pocs/template-app")).StatusCode.Should().Be(HttpStatusCode.OK);
        var list = await ListAsync();
        list.TemplateVersion.Should().NotBeNull();
        list.InstallationTemplate.Should().BeNull();
    }

    [Fact]
    public async Task OfferCodeablyOff_WithAnUpload_OffersOnlyTheInstallationsTemplate()
    {
        (await UploadAsync(Admins, PocZips.App(), "ours.zip")).StatusCode.Should().Be(HttpStatusCode.Created);
        (await ListAsync()).TemplateVersion.Should().NotBeNull("the switch is on");
        fixture.Pocs.Template.OfferCodeably = false;

        (await SendAsync(Ann, HttpMethod.Get, "/api/pocs/template-app")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var list = await ListAsync();
        list.TemplateVersion.Should().BeNull();
        list.InstallationTemplate!.FileName.Should().Be("ours.zip");
    }

    private async Task<PocListAnswer> ListAsync() =>
        (await (await SendAsync(Ann, HttpMethod.Get, "/api/pocs")).Content.ReadFromJsonAsync<PocListAnswer>())!;

    private async Task<IReadOnlyList<PocTemplateVersionView>> VersionsAsync()
    {
        var response = await SendAsync(Admins, HttpMethod.Get, Settings);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<List<PocTemplateVersionView>>())!;
    }

    private Task<HttpResponseMessage> UploadAsync(string group, byte[] zip, string fileName = "template.zip") =>
        SendAsync(group, HttpMethod.Post, Settings, new MultipartFormDataContent { { new ByteArrayContent(zip), "file", fileName } });

    private Task<HttpResponseMessage> SendAsync(string group, HttpMethod method, string path, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, path) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue(
            "Bearer", fixture.Issuer.Token(PocsAuthorityFixture.Audience, extra: [new Claim("groups", group)], subject: $"{group}-person"));
        return fixture.Server.Client.SendAsync(request);
    }
}
