using System.Net;
using System.Net.Http.Json;
using AgentSmith.Server.Services.Sketches;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Sketches;

/// <summary>2026-12-14-666cb: a share link serves its version inline and sandboxed without sign-in until it is revoked; links
/// are made, listed and revoked by whoever reaches the conversation, on its own door; anyone else, or a share id of another
/// conversation, gets the empty 404.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class SketchShareEndpointsTests(PocImportFixture fixture) : IClassFixture<PocImportFixture>
{
    private readonly PocImportClient _client = new(fixture);
    private readonly SketchSeed _seed = new(fixture);

    [Fact]
    public async Task SharedLink_ServesThePageSandboxedWithoutSignIn_UntilRevoked()
    {
        var session = await _seed.WorkItOutAsync("share-anon", "operators-person");
        var link = await ShareAsync(Operators, $"/api/spec-dialog/conversations/{session}/mocks/{SketchSeed.Key}/1/shares");

        var page = await fixture.Server.Client.GetAsync(link.Path);

        page.StatusCode.Should().Be(HttpStatusCode.OK);
        page.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
        page.Content.Headers.ContentDisposition.Should().BeNull("the page is shown inline");
        page.Headers.GetValues("Content-Security-Policy").Should().Equal("sandbox allow-scripts allow-forms");
        page.Headers.GetValues("X-Content-Type-Options").Should().Equal("nosniff");
        page.Headers.GetValues("Referrer-Policy").Should().Equal("no-referrer");
        page.Headers.GetValues("X-Robots-Tag").Should().Equal("noindex");
        page.Headers.CacheControl!.NoStore.Should().BeTrue("a revoked link stops at once");
        (await page.Content.ReadAsStringAsync()).Should().Be(SketchSeed.Page);

        (await _client.CallAsync(Operators, HttpMethod.Delete, $"/api/spec-dialog/conversations/{session}/shares/{link.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent);
        foreach (var path in new[] { link.Path, SketchShares.SharedPath + "unknown-token" })
        {
            var gone = await fixture.Server.Client.GetAsync(path);
            gone.StatusCode.Should().Be(HttpStatusCode.NotFound);
            gone.Content.Headers.ContentType!.MediaType.Should().Be("text/html");
            gone.Headers.GetValues("Content-Security-Policy").Should().Equal("sandbox allow-scripts allow-forms");
            (await gone.Content.ReadAsStringAsync()).Should().Contain("This sketch is no longer available.");
        }
    }

    [Fact]
    public async Task WorkItOutDoor_AStranger_AndAShareIdOfAnotherConversation_Are404()
    {
        var own = await _seed.WorkItOutAsync("share-own", "operators-person");
        var other = await _seed.WorkItOutAsync("share-other", "operators-person");
        var link = await ShareAsync(Operators, $"/api/spec-dialog/conversations/{own}/mocks/{SketchSeed.Key}/1/shares");

        (await _client.CallAsync(Admins, HttpMethod.Post, $"/api/spec-dialog/conversations/{own}/mocks/{SketchSeed.Key}/1/shares")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "another owner's conversation");
        (await _client.CallAsync(Admins, HttpMethod.Get, $"/api/spec-dialog/conversations/{own}/mocks/{SketchSeed.Key}/shares")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await _client.CallAsync(Operators, HttpMethod.Delete, $"/api/spec-dialog/conversations/{other}/shares/{link.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "the share belongs to another conversation");
        (await _client.CallAsync(Operators, HttpMethod.Post, $"/api/spec-dialog/conversations/{own}/mocks/{SketchSeed.Key}/7/shares")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a version the conversation does not hold");

        var listed = await _client.CallAsync(Operators, HttpMethod.Get, $"/api/spec-dialog/conversations/{own}/mocks/{SketchSeed.Key}/shares");
        (await listed.Content.ReadFromJsonAsync<List<SketchShareView>>())!.Select(s => s.Id).Should().Equal(link.Id);
    }

    [Fact]
    public async Task PocDoor_TheCoMakerListsAndRevokes_AStrangerAndAWorkItOutConversationAre404()
    {
        var shared = await _seed.PocAsync("share-poc", withCoMaker: true);
        var foreign = await _seed.PocAsync("share-poc-foreign");
        var design = await _seed.WorkItOutAsync("share-poc-design", "ann-person");
        var link = await ShareAsync(Ann, $"/api/pocs/sketches/{shared}/{SketchSeed.Key}/1/shares");

        var listed = await _client.CallAsync(Bob, HttpMethod.Get, $"/api/pocs/sketches/{shared}/{SketchSeed.Key}/shares");
        (await listed.Content.ReadFromJsonAsync<List<SketchShareView>>())!.Select(s => s.Path).Should().Equal(link.Path);
        (await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/sketches/{foreign}/{SketchSeed.Key}/1/shares")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "bob does not reach that PoC");
        (await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/sketches/{design}/{SketchSeed.Key}/1/shares")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a Work it out conversation is not this door's");
        (await _client.CallAsync(Bob, HttpMethod.Delete, $"/api/pocs/sketches/{shared}/shares/{link.Id}")).StatusCode
            .Should().Be(HttpStatusCode.NoContent, "a co-maker reaches the conversation");

        (await fixture.Server.Client.GetAsync(link.Path)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<SketchShareView> ShareAsync(string group, string path)
    {
        var response = await _client.CallAsync(group, HttpMethod.Post, path);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var view = (await response.Content.ReadFromJsonAsync<SketchShareView>())!;
        view.Path.Should().StartWith(SketchShares.SharedPath);
        return view;
    }
}
