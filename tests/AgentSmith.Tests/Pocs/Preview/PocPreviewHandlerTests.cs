using AgentSmith.Tests.TestSupport;
using AgentSmith.Tests.Pocs.Rollout;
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
            new PocPreviewTar(), Mock.Of<IPocPreviewSyncTransport>(), PreviewRig.Config()), PreviewRig.Config(), Heads(), _store);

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
            PreviewRig.Config()), PreviewRig.Config(), Heads(), _store);

        var result = await sync.ExecuteAsync(new PocPreviewSyncContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        posted.Should().HaveCount(2, "the head moved once while the first push ran");
        Encoding.UTF8.GetString(posted[1]).Should().Contain(PocPreviewTar.Replace);
    }

    // 2026-12-10-0bcea: a preview that came up is syncing, not awake — the sync makes it awake once the app answers.
    [Fact]
    public async Task Follow_ThePreviewAnswers_RecordsItSyncing()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan());
        var clock = new SkippingClock();
        var lines = new PocRolloutLines(Mock.Of<AgentSmith.Contracts.Events.IEventPublisher>(), Mock.Of<AgentSmith.Contracts.Events.IRunContextAccessor>(),
            NullLogger<PocRolloutLines>.Instance);
        var follow = new PocPreviewFollow(Mock.Of<IArgoCdClientFactory>(), new PocRolloutWatch(new PocRolloutVerdict(), lines, clock,
            NullLogger<PocRolloutWatch>.Instance), new PocAddressWatch(new FakeAddressProbe { Status = _ => 200 }, lines, clock), clock,
            NullLogger<PocPreviewFollow>.Instance);
        var config = PreviewRig.Config(c => c.Pocs.Targets[0].Argo = null);
        var handler = new PocPreviewFollowHandler(new PocPreviewRun(_store, config), follow, _store, config, new PocPreviewFailure(_store),
            new PocArgoParents(new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())), NullLogger<PocPreviewFollowHandler>.Instance);

        var result = await handler.ExecuteAsync(new PocPreviewFollowContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _store.Recorded.Should().Equal(PocPreviewStates.Syncing);
    }

    // 2026-12-10-0bcea: the folder the wake read is pushed as it is; the host answers the head; awake once the app answers.
    [Fact]
    public async Task Sync_PushesThePlansFiles_AsksTheHostForTheHead_AndWaitsForTheApp_ThenAwake()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan(head: "head-1") with { Files = [new ReferenceSetFile("a.ts", "1"u8.ToArray())] });
        var (transport, posted) = Transport(new PocPreviewSyncAnswer(202, """{"revision":1}"""));
        transport.SetupSequence(t => t.StatusAsync(It.IsAny<Uri>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PocPreviewSyncAnswer(200, """{"state":"building","revision":1}"""))
            .ReturnsAsync(new PocPreviewSyncAnswer(200, """{"state":"ready","revision":1}"""));

        var result = await SyncHandler(transport, HeadAt("head-1")).ExecuteAsync(new PocPreviewSyncContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _branches.Asked.Should().BeEmpty("the render's read is pushed, no sandbox reads the branch again");
        posted.Should().ContainSingle();
        transport.Verify(t => t.StatusAsync(new Uri("https://shop-preview.poc.example.internal/__codeably/sync/status"), "sync-token",
            It.IsAny<CancellationToken>()), Times.Exactly(2));
        _store.Recorded.Should().Equal(PocPreviewStates.Awake);
    }

    [Fact]
    public async Task Sync_TheHostSaysTheHeadMoved_ReadsItOnce_AndPushesItToo()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan(head: "head-1") with { Files = [new ReferenceSetFile("a.ts", "1"u8.ToArray())] });
        _branches.Answer = new PocBranchRead([new ReferenceSetFile("a.ts", "2"u8.ToArray())], "head-2", null, null);
        var (transport, posted) = Transport(new PocPreviewSyncAnswer(200, "ok"));

        var result = await SyncHandler(transport, HeadAt("head-2", "head-2")).ExecuteAsync(
            new PocPreviewSyncContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        _branches.Asked.Should().ContainSingle().Which.Revision.CommitSha.Should().Be("head-2");
        posted.Should().HaveCount(2);
    }

    [Fact]
    public async Task Sync_TheAppFailsToBuild_FailsNamingWhy_AndIsNotAwake()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan(head: "head-1") with { Files = [new ReferenceSetFile("a.ts", "1"u8.ToArray())] });
        var (transport, _) = Transport(new PocPreviewSyncAnswer(202, "{}"));
        transport.Setup(t => t.StatusAsync(It.IsAny<Uri>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PocPreviewSyncAnswer(200, """{"state":"failed","error":"npm install ended with 1"}"""));

        var result = await SyncHandler(transport, HeadAt("head-1")).ExecuteAsync(new PocPreviewSyncContext(pipeline, Project(), PocSeeds.From(pipeline)), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("npm install ended with 1");
        _store.Recorded.Should().Equal(PocPreviewStates.Unsynced);
    }

    // A dev server before template 1.1.0 answers 200 once it is done: ready at once, no status asked.
    [Fact]
    public async Task Sync_AnOldDevServersOk_IsReady_WithoutAskingTheStatus()
    {
        var pipeline = Pipeline(PipelinePresets.PocPreviewWakeName);
        pipeline.Set(ContextKeys.PocPreviewPlan, PreviewRig.Plan(head: "head-1") with { Files = [new ReferenceSetFile("a.ts", "1"u8.ToArray())] });
        var (transport, _) = Transport(new PocPreviewSyncAnswer(200, """{"written":1}"""));

        (await SyncHandler(transport, HeadAt("head-1")).ExecuteAsync(new PocPreviewSyncContext(pipeline, Project(), PocSeeds.From(pipeline)), default))
            .IsSuccess.Should().BeTrue();

        transport.Verify(t => t.StatusAsync(It.IsAny<Uri>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _store.Recorded.Should().Equal(PocPreviewStates.Awake);
    }

    private static (Mock<IPocPreviewSyncTransport> Transport, List<byte[]> Posted) Transport(PocPreviewSyncAnswer answer)
    {
        var posted = new List<byte[]>();
        var transport = new Mock<IPocPreviewSyncTransport>();
        transport.Setup(t => t.PostAsync(It.IsAny<Uri>(), It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<Uri, string, byte[], CancellationToken>((_, _, body, _) => posted.Add(body)).ReturnsAsync(answer);
        return (transport, posted);
    }

    private PocPreviewSyncHandler SyncHandler(Mock<IPocPreviewSyncTransport> transport, ISourceProviderFactory sources)
    {
        var values = new Mock<IPocVariableValues>();
        values.Setup(v => v.ReadPreviewAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(new PocVariableValues(
            new Dictionary<string, AgentSmith.Contracts.Models.SecretInput> { [PocPreviewSecretNames.SyncToken] = new("sync-token") }, new Dictionary<string, string>()));
        var config = WithSourceRepo();
        return new PocPreviewSyncHandler(Run(), _branches, new PocPreviewSync(_store, values.Object, new PocPreviewTar(), transport.Object, config,
            new SkippingClock()), config, new PocBranchHead(new PocBranchPlaces(config, new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())),
            sources, NullLogger<PocBranchHead>.Instance), _store);
    }

    private static PocsConfigSource WithSourceRepo() =>
        PreviewRig.Config(c => c.Repos[c.Pocs.Targets[0].SourceRepo] = new RepoConnection { Name = "poc-src", Url = "https://git.example/poc-src.git" });

    // A host that answers the branch head, one answer per ask.
    private static ISourceProviderFactory HeadAt(params string[] heads)
    {
        var provider = new Mock<ISourceProvider>();
        var answers = new Queue<string>(heads);
        provider.As<IBranchHeadReader>().Setup(h => h.GetBranchHeadAsync(It.IsAny<BranchName>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => answers.Count > 1 ? answers.Dequeue() : answers.Peek());
        var sources = new Mock<ISourceProviderFactory>();
        sources.Setup(f => f.Create(It.IsAny<RepoConnection>())).Returns(provider.Object);
        return sources.Object;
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
            new PocPreviewFrame(PreviewRig.Config(), DashboardAddressRig.None)), _store, PreviewRig.Config(), new PocPreviewFailure(_store));

    private PocPreviewCommitHandler Commit() =>
        new(Run(), new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), PreviewRig.Config(), new PocPreviewEnv(),
            new PocPreviewCommit(new FakeGitOpsBranch(), new PocPreviewTemplate(new PocYamlFill()), PocRenderRig.Render(), new PocPreviewFile(),
                PocRenderRig.SealedDocuments(new PocDeployFile()), _store),
            new PocPreviewFailure(_store), new PocPreviewRemoval(Run(), new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), PreviewRig.Config(),
                new FakeGitOpsBranch(), new PocPreviewFile(), _store), NullLogger<PocPreviewCommitHandler>.Instance);

    // A host that answers no heads: the sync reads the branch the old way.
    private static PocBranchHead Heads(ISourceProviderFactory? sources = null) =>
        new(new PocBranchPlaces(PreviewRig.Config(), new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())),
            sources ?? Mock.Of<ISourceProviderFactory>(), NullLogger<PocBranchHead>.Instance);

    private PocPreviewFollowHandler Follow() =>
        new(Run(), new PocPreviewFollow(Mock.Of<IArgoCdClientFactory>(), null!, null!, new SkippingClock(), NullLogger<PocPreviewFollow>.Instance),
            _store, PreviewRig.Config(), new PocPreviewFailure(_store), new PocArgoParents(new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>())),
            NullLogger<PocPreviewFollowHandler>.Instance);

    private PocPreviewSealHandler Seal() =>
        new(Run(), null!, [], null!, new PocPreviewEnv(), PreviewRig.Config(), new PocPreviewFailure(_store), null!, null!);

    private static PipelineContext Pipeline(string preset)
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.PipelineName, preset);
        pipeline.Set(ContextKeys.PocId, "7");
        return pipeline;
    }

    private static ResolvedProject Project() => new() { Name = "poc-ann" };
}
