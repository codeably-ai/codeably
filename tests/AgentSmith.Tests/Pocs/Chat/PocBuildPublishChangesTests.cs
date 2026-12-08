using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: the turn's push — nothing changed pushes nothing; changes go to the preview first, then to the
/// branch; a failure is said in the reply and the step still ends green.</summary>
public sealed class PocBuildPublishChangesTests
{
    private readonly Mock<IPocPreviewStore> _previews = new();
    private readonly PocBuildTurn _turn = new("conv-1", "ann-person", 7);

    public PocBuildPublishChangesTests() =>
        _previews.Setup(p => p.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(
            new PocPreviewSubject(7, "shop", "shop", "gone", "poc/gone/shop", "pocs/shop", null, null, null, null));

    [Fact]
    public void Diff_NamesNewAndChangedFiles_AndTheDeletedOnes()
    {
        var (changed, deleted) = PocBuildPublisher.Diff(
            [new("a.ts", 1, "x"), new("b.ts", 1, "y"), new("c.ts", 1, "z")], [new("a.ts", 1, "x"), new("b.ts", 2, "y2"), new("d.ts", 1, "w")]);

        changed.Select(e => e.Path).Should().Equal("b.ts", "d.ts");
        deleted.Should().Equal("c.ts");
    }

    [Fact]
    public async Task Publish_NothingChanged_PushesNothing()
    {
        _turn.Use(new PocBuildSandbox("k", "conv-1", Sandbox("5 x a.ts\nend\n")), Mock.Of<IPocBuildSandboxes>());
        _turn.Snapshot = [new("a.ts", 5, "x")];

        (await Publisher().PublishAsync(_turn, CancellationToken.None)).Should().Be("Nothing changed since the last push.");
        _previews.Verify(p => p.TouchAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Step_AFailedPush_IsSaidInTheReply_AndTheStepEndsGreen()
    {
        _turn.Use(new PocBuildSandbox("k", "conv-1", Sandbox("5 x2 a.ts\nend\n")), Mock.Of<IPocBuildSandboxes>());
        _turn.Snapshot = [new("a.ts", 5, "x")];
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocBuildTurn, _turn);
        pipeline.Set(ContextKeys.MasterAnswer, "The header is blue now.");

        var result = await new PocBuildPublishChangesHandler(Publisher()).ExecuteAsync(new PocBuildPublishChangesContext(pipeline), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        pipeline.Get<string>(ContextKeys.MasterAnswer).Should().StartWith("The header is blue now.").And.Contain("were not pushed").And.Contain("gone");
        _turn.Snapshot.Single().Sha.Should().Be("x", "what did not reach git is pushed again next time");
    }

    private static RecordingBuildSandbox Sandbox(string manifest) => new RecordingBuildSandbox()
        .Answer(s => s.Args?.Contains(PocBuildPaths.Root) == true, manifest)
        .Answer(s => s.Args?.Count > 1 && s.Args[1].Contains("tail -c"), "0 aGVsbG8=\nend 1\n");

    private PocBuildPublisher Publisher() => new(
        new PocBuildManifest(), new PocBranchBytes(new PocBranchSliceScript()),
        new PocPreviewSync(_previews.Object, Mock.Of<IPocVariableValues>(), Mock.Of<IPocBranchFiles>(), new PocPreviewTar(),
            Mock.Of<IPocPreviewSyncTransport>(), new PocsConfigSource()),
        new PocBuildBranchWrite(null!, new PocsConfigSource(), new PocTargetRepos(Mock.Of<AgentSmith.Contracts.Services.IConnectionRepoUrlBuilder>())),
        _previews.Object, NullLogger<PocBuildPublisher>.Instance);
}
