using System.Text;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Builders;
using AgentSmith.Application.Services.Handlers;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs.Branch;
using AgentSmith.Tests.Pocs.Build;
using AgentSmith.Tests.Pocs.GitOps;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the five preview steps — render plans a wake and settles a sleep of a preview never committed; a step
/// that finds no plan fails, leaving a wake failed for the sleeper; a settled sleep commits nothing; the sync needs the
/// head the render read. The builders carry the server's seeds.
/// </summary>
public sealed class PocPreviewHandlerTests
{
    private readonly FakePreviewStore _store = new(PreviewRig.Subject());
    private readonly FakeBranchFiles _branches = new();

    [Fact]
    public async Task Render_AWake_SetsThePlan()
    {
        _branches.Answer = new PocBranchRead([new ReferenceSetFile(PocTemplateAppFiles.VersionFile, Encoding.UTF8.GetBytes(PreviewRig.Version))], "head-1", null, null);
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);

        var result = await Render().ExecuteAsync(new PocPreviewRenderContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        pipeline.Get<PocPreviewPlan>(ContextKeys.PocPreviewPlan).HeadSha.Should().Be("head-1");
    }

    [Fact]
    public async Task Render_ARefusedWake_LeavesThePreviewFailed()
    {
        _branches.Answer = PocBranchRead.Failed("no branch");
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);

        var result = await Render().ExecuteAsync(new PocPreviewRenderContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeFalse();
        _store.Recorded.Should().Equal(PocPreviewStates.Failed);
    }

    [Fact]
    public async Task Render_ASleepOfAPreviewNeverCommitted_IsRecordedAsleep_AndSettles_SoTheCommitWritesNothing()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewSleepName);

        await Render().ExecuteAsync(new PocPreviewRenderContext(pipeline, Project(), PocSeeds.From(pipeline)), default);
        var commit = await Commit().ExecuteAsync(new PocPreviewCommitContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        _store.Recorded.Should().Equal(PocPreviewStates.Asleep);
        PocPreviewRun.Settled(pipeline).Should().BeTrue();
        commit.Message.Should().Contain("Nothing to commit");
    }

    [Fact]
    public async Task Commit_Follow_Seal_WithoutAPlan_FailTheWake()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        var seeds = PocSeeds.From(pipeline);

        (await Commit().ExecuteAsync(new PocPreviewCommitContext(pipeline, Project(), seeds), default)).Message.Should().Contain("did not run first");
        (await Follow().ExecuteAsync(new PocPreviewFollowContext(pipeline, Project(), seeds), default)).Message.Should().Contain("did not run first");
        (await Seal().ExecuteAsync(new PocPreviewSealContext(pipeline, Project(), seeds), default)).Message.Should().Contain("did not run first");
        _store.Recorded.Should().Equal(PocPreviewStates.Failed, PocPreviewStates.Failed, PocPreviewStates.Failed);
    }

    [Fact]
    public async Task Sync_WithoutTheRendersHead_Fails()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan(head: null));
        var sync = new PocPreviewSyncHandler(Run(), _branches, new PocPreviewSync(_store, Mock.Of<IPocVariableValues>(),
            new PocPreviewTar(), Mock.Of<IPocPreviewSyncTransport>(), PreviewRig.Config()), PreviewRig.Config());

        var result = await sync.ExecuteAsync(new PocPreviewSyncContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.Message.Should().Contain("named no branch head");
    }

    [Fact]
    public async Task Sync_AHeadThatMovedDuringThePush_IsPushedWholeToo()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan(head: "head-1"));
        _branches.Answer = new PocBranchRead([new ReferenceSetFile("a.ts", "1"u8.ToArray())], "head-1", null, null);
        _branches.HeadAnswers.Enqueue(new PocBranchRead([new ReferenceSetFile("a.ts", "2"u8.ToArray())], "head-2", null, null));
        _branches.HeadAnswers.Enqueue(new PocBranchRead([new ReferenceSetFile("a.ts", "2"u8.ToArray())], "head-2", null, null));
        var posted = new List<byte[]>();
        var values = new Mock<IPocVariableValues>();
        values.Setup(v => v.ReadPreviewAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(
            new Dictionary<string, AgentSmith.Contracts.Models.SecretInput> { [PocPreviewSecretNames.SyncToken] = new("sync-token") }, new Dictionary<string, string>()));
        var transport = new Mock<IPocPreviewSyncTransport>();
        transport.Setup(t => t.PostAsync(It.IsAny<Uri>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<Uri, string, byte[], CancellationToken>((_, _, body, _) => posted.Add(body)).ReturnsAsync(new PocPreviewSyncAnswer(200, "ok"));
        var sync = new PocPreviewSyncHandler(Run(), _branches, new PocPreviewSync(_store, values.Object, new PocPreviewTar(), transport.Object,
            PreviewRig.Config()), PreviewRig.Config());

        var result = await sync.ExecuteAsync(new PocPreviewSyncContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        posted.Should().HaveCount(2, "the head moved once while the first push ran");
        Encoding.UTF8.GetString(posted[1]).Should().Contain(PocPreviewTar.Replace);
    }

    // 2026-12-07-77d3f, after the code review of PR #1132: a draft's removal takes the preview gate first, so a wake under way
    // cannot commit the preview's file again after it was deleted.
    [Fact]
    public async Task DraftRemoval_WhileAPreviewRunIsUnderWay_FailsAndDeletesNothing()
    {
        var pipeline = Pipeline(PipelinePresets.PocDraftRemoveName);
        pipeline.Set(ContextKeys.RunId, "remove-1");
        _store.PreviewRunHeldBy = "wake-9";

        var result = await Commit().ExecuteAsync(new PocPreviewCommitContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("wake-9").And.Contain("lifetime pass");
        _store.Forgotten.Should().Be(0);
    }

    [Fact]
    public async Task DraftRemoval_TakesThePreviewGateForItsOwnRun()
    {
        var pipeline = Pipeline(PipelinePresets.PocDraftRemoveName);
        pipeline.Set(ContextKeys.RunId, "remove-1");

        await Commit().ExecuteAsync(new PocPreviewCommitContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        _store.ClaimedFor.Should().Equal("remove-1");
    }

    [Fact]
    public void Builders_CarryTheSeeds()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        IContextBuilder[] builders = [new PocPreviewRenderContextBuilder(), new PocPreviewSealContextBuilder(), new PocPreviewCommitContextBuilder(),
            new PocPreviewFollowContextBuilder(), new PocPreviewSyncContextBuilder()];

        var contexts = builders.Select(b => b.Build(new PipelineCommand(CommandNames.PocPreviewRender), Project(), pipeline)).ToList();

        contexts.Select(c => c.GetType()).Should().Equal(typeof(PocPreviewRenderContext), typeof(PocPreviewSealContext),
            typeof(PocPreviewCommitContext), typeof(PocPreviewFollowContext), typeof(PocPreviewSyncContext));
        ((PocPreviewRenderContext)contexts[0]).Seeds.PocId.Should().Be(7);
    }

    private PocPreviewRun Run() => new(_store, PreviewRig.Config());

    private PocPreviewRenderHandler Render() =>
        new(Run(), new PocPreviewPlanner(new PocPreviewPlace(_store), _branches, new PocPreviewImage(PreviewRig.DevImages()),
            new PocPreviewFrame(PreviewRig.Config())), _store, PreviewRig.Config(), new PocPreviewFailure(_store));

    private PocPreviewCommitHandler Commit() =>
        new(Run(), new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), PreviewRig.Config(), new PocPreviewEnv(),
            new PocPreviewCommit(new FakeGitOpsBranch(), new PocPreviewTemplate(new PocYamlFill()), PocRenderRig.Render(), new PocPreviewFile(),
                PocRenderRig.SealedDocuments(new PocDeployFile()), _store),
            new PocPreviewFailure(_store), new PocPreviewRemoval(Run(), new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), PreviewRig.Config(),
                new FakeGitOpsBranch(), new PocPreviewFile(), _store), NullLogger<PocPreviewCommitHandler>.Instance);

    private PocPreviewFollowHandler Follow() =>
        new(Run(), new PocPreviewFollow(Mock.Of<IArgoCdClientFactory>(), null!, null!, new SkippingClock(), NullLogger<PocPreviewFollow>.Instance),
            _store, PreviewRig.Config(), new PocPreviewFailure(_store), NullLogger<PocPreviewFollowHandler>.Instance);

    private PocPreviewSealHandler Seal() =>
        new(Run(), null!, [], null!, new PocPreviewEnv(), PreviewRig.Config(), new PocPreviewFailure(_store));

    private static PipelineContext Pipeline(string preset)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PipelineName, preset);
        pipeline.Set(ContextKeys.PocId, "7");
        return pipeline;
    }

    private static ResolvedProject Project() => new() { Name = "poc-ann" };
}
