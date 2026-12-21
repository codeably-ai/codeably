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

/// <summary>2026-12-07-77d3f: the turn's push — nothing changed pushes nothing; changes go to the branch, then to the
/// preview; a folder over pocs.archive's bounds is refused from the listing before a byte is read; a failure is said in
/// the reply and the step still ends green.</summary>
public sealed class PocBuildPublishChangesTests
{
    private readonly Mock<IPocPreviewStore> _previews = new();
    private readonly PocBuildTurn _turn = new("conv-1", "ann-person", 7);

    public PocBuildPublishChangesTests() =>
        _previews.Setup(p => p.ReadAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(
            new PocPreviewSubject(new PreviewId(70), 7, "shop", "shop", "gone", "poc/gone/shop", "pocs/shop", null, null, null, null));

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

    [Fact]
    public void Oversize_FromTheListingsSizes_NamesTheKey()
    {
        var limits = new AgentSmith.Contracts.Models.Configuration.PocArchiveLimits { MaxUnpackedMb = 1, MaxEntries = 2 };

        PocBuildPublisher.Oversize([new("a.ts", 600_000, "x"), new("b.ts", 600_000, "y")], limits).Should().Contain("pocs.archive.max_unpacked_mb (1 MB)");
        PocBuildPublisher.Oversize([new("a", 1, "x"), new("b", 1, "y"), new("c", 1, "z")], limits).Should().Contain("pocs.archive.max_entries (2)");
        PocBuildPublisher.Oversize([new("a.ts", 10, "x")], limits).Should().BeNull();
    }

    [Fact]
    public async Task Publish_AFolderOverTheBound_ReadsNoFile()
    {
        var sandbox = Sandbox($"{200L * 1024 * 1024} x2 big.bin\nend\n");
        _turn.Use(new PocBuildSandbox("k", "conv-1", sandbox), Mock.Of<IPocBuildSandboxes>());
        _turn.Snapshot = [];

        (await Publisher().PublishAsync(_turn, CancellationToken.None)).Should().Contain(AgentSmith.Contracts.Models.Configuration.PocArchiveLimits.MaxUnpackedMbKey);
        sandbox.Steps.Should().ContainSingle("only the listing ran");
    }

    // 2026-12-10-0bceb: a red check pushes nothing and hands its output on; the turn's end sends the master back once.
    [Fact]
    public async Task Publish_ARedCheck_PushesNothing_KeepsTheSnapshot_AndAnswersWithTheOutput()
    {
        var sandbox = Sandbox("5 x2 a.ts\nend\n").Answer(IsCheck, "web/src/App.tsx(3,7): error TS2322", exit: 1);
        _turn.Use(new PocBuildSandbox("k", "conv-1", sandbox), Mock.Of<IPocBuildSandboxes>());
        _turn.Snapshot = [new("a.ts", 5, "x")];

        var said = await Publisher().PublishAsync(_turn, CancellationToken.None);

        said.Should().StartWith("Not pushed").And.Contain("error TS2322");
        _turn.CheckRed.Should().Contain("error TS2322");
        _turn.Snapshot.Single().Sha.Should().Be("x");
        sandbox.Steps.Should().NotContain(s => s.Args != null && s.Args.Count > 1 && s.Args[1].Contains("tail -c"), "no file is read for a push");
        _previews.Verify(p => p.TouchAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(3)] // the template has no check script
    [InlineData(4)] // the package files differ from the dev image's
    public async Task Publish_AnUncheckedChange_IsPushed(int exit)
    {
        var sandbox = Sandbox("5 x2 a.ts\nend\n").Answer(IsCheck, string.Empty, exit);
        _turn.Use(new PocBuildSandbox("k", "conv-1", sandbox), Mock.Of<IPocBuildSandboxes>());
        _turn.Snapshot = [new("a.ts", 5, "x")];

        var said = await Publisher().PublishAsync(_turn, CancellationToken.None);

        said.Should().NotStartWith("Not pushed").And.Contain("were not pushed", "it reached the branch write, which this rig fails");
        _turn.CheckRed.Should().BeNull();
    }

    [Fact]
    public async Task Step_ARedCheck_SendsTheMasterBackOnce_KeepingItsFirstAnswer()
    {
        _turn.Use(new PocBuildSandbox("k", "conv-1", Sandbox("5 x2 a.ts\nend\n").Answer(IsCheck, "error TS2322", exit: 1)), Mock.Of<IPocBuildSandboxes>());
        _turn.Snapshot = [new("a.ts", 5, "x")];
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocBuildTurn, _turn);
        pipeline.Set(ContextKeys.MasterAnswer, "The map shows Europe now.");
        var step = new PocBuildPublishChangesHandler(Publisher());

        var first = await step.ExecuteAsync(new PocBuildPublishChangesContext(pipeline), CancellationToken.None);

        first.InsertNext!.Select(c => c.Name).Should().Equal(CommandNames.AgenticMaster, CommandNames.PocBuildPublishChanges);
        pipeline.Get<string>(ContextKeys.PocBuildCheckRed).Should().Contain("error TS2322");

        pipeline.Set(ContextKeys.MasterAnswer, "Fixed the type.");
        var second = await step.ExecuteAsync(new PocBuildPublishChangesContext(pipeline), CancellationToken.None);

        second.InsertNext.Should().BeNull("one repair pass, never a second");
        var reply = pipeline.Get<string>(ContextKeys.MasterAnswer);
        reply.Should().StartWith("The map shows Europe now.").And.Contain(PocBuildPublishChangesHandler.NotShown).And.NotContain("TS2322");
        reply.Should().NotContain("Fixed the type.");
    }

    [Fact]
    public async Task Step_ARepairThatTurnsGreen_RepliesWithTheFirstAnswer_AndNoNotShown()
    {
        var sandbox = Sandbox("5 x2 a.ts\nend\n");
        _turn.Use(new PocBuildSandbox("k", "conv-1", sandbox), Mock.Of<IPocBuildSandboxes>());
        _turn.Snapshot = [new("a.ts", 5, "x2")];
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PocBuildTurn, _turn);
        pipeline.Set(ContextKeys.PocBuildCheckRed, "error TS2322");
        pipeline.Set(ContextKeys.PocBuildFirstAnswer, "The map shows Europe now.");
        pipeline.Set(ContextKeys.MasterAnswer, "Fixed.");

        var result = await new PocBuildPublishChangesHandler(Publisher()).ExecuteAsync(new PocBuildPublishChangesContext(pipeline), CancellationToken.None);

        result.InsertNext.Should().BeNull();
        pipeline.Get<string>(ContextKeys.MasterAnswer).Should().Be("The map shows Europe now.");
    }

    private static bool IsCheck(AgentSmith.Sandbox.Wire.Step step) =>
        step.Args?.Count > 1 && step.Args[1].Contains("npm run --silent check", StringComparison.Ordinal);

    private static RecordingBuildSandbox Sandbox(string manifest) => new RecordingBuildSandbox()
        .Answer(s => s.Args?.Contains(PocBuildPaths.Root) == true, manifest)
        .Answer(s => s.Args?.Count > 1 && s.Args[1].Contains("tail -c"), "0 aGVsbG8=\nend 1\n");

    private PocBuildPublisher Publisher() => new(
        new PocBuildManifest(), new PocBranchBytes(new PocBranchSliceScript()),
        new PocPreviewSync(_previews.Object, Mock.Of<IPocVariableValues>(), new PocPreviewTar(),
            Mock.Of<IPocPreviewSyncTransport>(), new PocsConfigSource()),
        new PocBuildBranchWrite(null!, new PocsConfigSource(), new PocTargetRepos(Mock.Of<AgentSmith.Contracts.Services.IConnectionRepoUrlBuilder>())),
        _previews.Object, new PocsConfigSource(), new PocChangeCheck(new PocsConfigSource()), NullLogger<PocBuildPublisher>.Instance);
}
