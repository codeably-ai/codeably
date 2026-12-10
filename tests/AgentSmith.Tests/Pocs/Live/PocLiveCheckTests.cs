using AgentSmith.Application.Services.Pocs.Live;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Tests.Pocs.Rollout;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Live;

/// <summary>2026-12-10-0e50b: the live check tells a file the PoC serves from a single-page app's fallback by the content
/// headers, says whether the root answers without sign-in, and notes only — it never blocks.</summary>
public sealed class PocLiveCheckTests
{
    private static readonly Uri Origin = new("https://todo.poc.example.internal");
    private readonly FakeAddressProbe _probe = new() { Status = _ => 200 };

    [Fact]
    public async Task Run_AFileUnlikeTheRoot_IsExposed()
    {
        _probe.Content = url => url.AbsolutePath == "/.env" ? ("text/plain", 87) : ("text/html", 512);

        var result = await new PocLiveCheck(_probe, new PocExposurePaths()).RunAsync(Origin, TimeSpan.FromSeconds(1), default);

        result.Exposed.Should().ContainSingle().Which.Url.AbsolutePath.Should().Be("/.env");
        result.Verdict().Blocks.Should().BeEmpty();
        result.Verdict().Notes.Select(n => n.Id).Should().Equal("live:anonymous", "live:/.env");
        result.Sentence().Should().Contain("answers without sign-in").And.Contain("/.env").And.Contain("not blocked");
    }

    [Fact]
    public async Task Run_EveryPathAnswersTheRootsPage_NothingIsExposed()
    {
        var result = await new PocLiveCheck(_probe, new PocExposurePaths()).RunAsync(Origin, TimeSpan.FromSeconds(1), default);

        result.Exposed.Should().BeEmpty("a single-page app answers every path with its index");
        result.Tried.Should().Be(new PocExposurePaths().All.Count);
        result.Sentence().Should().Contain($"none of the {result.Tried} checked paths");
    }

    [Fact]
    public async Task Run_RootRedirectsToASignIn_IsNotAnonymous()
    {
        _probe.Status = url => url.AbsolutePath == "/" ? 302 : 404;
        _probe.Location = url => url.AbsolutePath == "/" ? new Uri("https://login.example/authorize") : null;

        var result = await new PocLiveCheck(_probe, new PocExposurePaths()).RunAsync(Origin, TimeSpan.FromSeconds(1), default);

        result.Anonymous.Should().BeFalse();
        result.Verdict().Notes.Should().BeEmpty();
        result.Sentence().Should().Contain("does not serve the app to an anonymous caller").And.Contain("login.example");
    }

    [Fact]
    public async Task Run_RootGivesNoAnswer_TriesNoPath()
    {
        _probe.Status = _ => null;

        var result = await new PocLiveCheck(_probe, new PocExposurePaths()).RunAsync(Origin, TimeSpan.FromSeconds(1), default);

        result.Reached.Should().BeFalse();
        _probe.Probed.Should().ContainSingle();
    }

    [Theory]
    [InlineData(200, "text/plain", 87L, true)]
    [InlineData(200, "text/html", 512L, false)]
    [InlineData(404, "text/plain", 87L, false)]
    [InlineData(302, "text/plain", 87L, false)]
    public void IsExposed_OnlyA2xxOfItsOwn(int status, string type, long length, bool exposed)
    {
        var root = new PocAddressAnswer(Origin, 200) { ContentType = "text/html", ContentLength = 512 };
        var answer = new PocAddressAnswer(new Uri(Origin, "/x"), status) { ContentType = type, ContentLength = length };

        PocLiveCheck.IsExposed(answer, root).Should().Be(exposed);
    }

    [Fact]
    public void Paths_AreEmbedded_AndParseSkipsCommentsAndBlanks()
    {
        new PocExposurePaths().All.Should().Contain(["/.env", "/.git/HEAD"]).And.OnlyContain(p => p.StartsWith('/'));
        PocExposurePaths.Parse("# note\n\n/.env\n  /a \nnot-a-path\n").Should().Equal("/.env", "/a");
    }
}
