using AgentSmith.Tests.TestSupport;
using System.Text;
using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;
using AgentSmith.Tests.Pocs.Branch;
using AgentSmith.Tests.Pocs.Build;
using AgentSmith.Tests.Pocs.GitOps;
using AgentSmith.Tests.Pocs.Rollout;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: what a preview is rendered from — codeably's own template and chart, never the operator's; its place
/// (namespace, host, nobody else's); the plan of a wake (the folder's TEMPLATE_VERSION, its dev image by digest) and of a
/// sleep; the run it starts from; how a failed wake is left; and how a wake is followed until it answers.
/// </summary>
public sealed class PocPreviewRenderTests
{
    private readonly FakePreviewStore _store = new(PreviewRig.Subject());
    private readonly FakeBranchFiles _branches = new();

    [Fact]
    public void Template_IsAnApplicationOverThePreviewChart_TheLimitsFilled_ThePlaceholdersLeft()
    {
        var target = PocRenderRig.Target();

        var file = new PocPreviewTemplate(new PocYamlFill()).Render(target, PocRenderRig.Source, new PocPreviewConfig { MemoryLimit = "768Mi" });

        file.Text.Should().Contain("kind: Namespace").And.Contain("kind: Application").And.Contain("poc-{app}-preview")
            .And.Contain("path: \"poc-template/preview-chart\"").And.Contain("\"768Mi\"").And.Contain("\"2Gi\"")
            .And.Contain("{image}").And.NotContain("@@");
        PocPreviewTemplate.Chart(target).Should().Be("poc-template/preview-chart");
    }

    // 2026-12-10-110b: what the preview Application reads — argo.repo_url when set, else the GitOps URL; the chart; the branch.
    [Fact]
    public void Source_WithoutArgoRepoUrl_ReadsTheGitOpsUrl_TheChartAndTheBranch()
    {
        var target = PocRenderRig.Target();
        target.Argo = null;

        var source = PocPreviewTemplate.Source(target, PocRenderRig.Source);

        source.Should().Be(new PocPreviewSourceView(PocRenderRig.Source.RepoUrl, "poc-template/preview-chart", "main"));
    }

    [Fact]
    public void Source_WithArgoRepoUrl_ReadsItTrimmed_AndRenderFillsTheSame()
    {
        var target = PocRenderRig.Target();
        target.Argo = new PocArgoConfig { RepoUrl = "  https://git.example.com/platform/argo-view.git " };

        var source = PocPreviewTemplate.Source(target, PocRenderRig.Source);
        var file = new PocPreviewTemplate(new PocYamlFill()).Render(target, PocRenderRig.Source, new PocPreviewConfig());

        source.RepoUrl.Should().Be("https://git.example.com/platform/argo-view.git");
        file.Text.Should().Contain($"\"{source.RepoUrl}\"").And.Contain($"\"{source.ChartPath}\"");
    }

    [Fact]
    public void Chart_RunsTheDevServerHardened_OnTheTargetsGateway()
    {
        var chart = new PocPreviewTemplate(new PocYamlFill()).RenderChart(PocRenderRig.Target()).ToDictionary(f => f.Name, f => f.Text);

        chart.Keys.Should().BeEquivalentTo(PocPreviewTemplate.ChartFiles.Select(f => f.Path));
        chart["values.yaml"].Should().Contain("\"poc-gateway\"").And.Contain("\"gateway-system\"").And.NotContain("@@");
        chart["templates/deployment.yaml"].Should().Contain("readOnlyRootFilesystem: true").And.Contain("/work")
            .And.Contain("/healthz").And.Contain("codeably.ai/variables-checksum");
    }

    [Fact]
    public async Task Wake_PlansTheFoldersTemplateVersion_ByDigest_AtTheBranchHead()
    {
        _branches.Answer = Folder(PreviewRig.Version);

        var (plan, refused) = await Planner().WakeAsync(PreviewRig.Subject(), PocRenderRig.Target(), new PocArchiveLimits(), null, default);

        refused.Should().BeNull();
        plan.Should().BeEquivalentTo(new PocPreviewPlan("poc-shop-preview", "shop-preview.poc.example.internal", "ghcr.io", "codeably-ai/poc-template-dev",
            PreviewRig.DevDigest, 1, PreviewRig.Version, "head-1", PocPreviewFrame.Nobody), o => o.Excluding(p => p.Files));
        plan!.Files.Should().BeSameAs(_branches.Answer!.Files, "2026-12-10-0bcea: the sync pushes the folder the wake read");
        _branches.Asked.Should().ContainSingle().Which.Kind.Should().Be("head");
    }

    [Fact]
    public async Task Wake_AFolderNotBuiltFromTheTemplate_IsRefused()
    {
        _branches.Answer = new PocBranchRead([new ReferenceSetFile("index.html", "x"u8.ToArray())], "head-1", null, null);

        var (plan, refused) = await Planner().WakeAsync(PreviewRig.Subject(), PocRenderRig.Target(), new PocArchiveLimits(), null, default);

        plan.Should().BeNull();
        refused.Should().Contain("was not built from the template app").And.Contain(PocTemplateAppFiles.VersionFile);
    }

    [Fact]
    public async Task Wake_AVersionWithoutADevImage_IsRefusedWithTheSentence()
    {
        _branches.Answer = Folder("0.0.1");

        var (_, refused) = await Planner().WakeAsync(PreviewRig.Subject(), PocRenderRig.Target(), new PocArchiveLimits(), null, default);

        refused.Should().Contain("no dev image is recorded for template version 0.0.1");
    }

    [Fact]
    public async Task Sleep_PlansZeroReplicas_OfTheVersionLastRun_WithoutReadingTheBranch()
    {
        var (plan, _) = await Planner().SleepAsync(PreviewRig.Subject(), PocRenderRig.Target(), PreviewRig.Version, default);

        (plan!.Replicas, plan.Wakes, plan.HeadSha).Should().Be((0, false, (string?)null));
        _branches.Asked.Should().BeEmpty();
    }

    [Fact]
    public async Task Place_ANamespaceOver63_AHostHeldByAnother_AndNoPattern_AreRefused()
    {
        var place = new PocPreviewPlace(_store);
        var target = PocRenderRig.Target();

        (await place.ResolveAsync(PreviewRig.Subject(name: new string('a', 52)), target, default)).Refusal.Should().Contain("longer than 63");
        _store.Holder = "shop-preview";
        (await place.ResolveAsync(PreviewRig.Subject(), target, default)).Refusal.Should().Contain("belongs to the PoC 'shop-preview'");
        _store.Holder = null;
        target.DomainPattern = "";
        (await place.ResolveAsync(PreviewRig.Subject(), target, default)).Refusal.Should().Contain("domain_pattern");
    }

    [Fact]
    public async Task Run_ResolvesThePocAndItsTarget_OrSaysWhy()
    {
        var run = new PocPreviewRun(_store, PreviewRig.Config());

        (await run.ResolveAsync(Seeds(7), default)).Target!.Name.Should().Be("main");
        (await run.ResolveAsync(Seeds(null), default)).Refusal.Should().Contain("seeded with");
        _store.Subject = PreviewRig.Subject() with { Target = "gone" };
        (await run.ResolveAsync(Seeds(7), default)).Refusal.Should().Contain("'gone'");
    }

    [Fact]
    public void Run_WakesUnlessThePipelineIsTheSleep_AndIsSettledOnlyOnceMarked()
    {
        var sleep = new PipelineContext();
        sleep.Set(ContextKeys.PipelineName, PipelinePresets.PocPreviewSleepName);
        var wake = new PipelineContext();
        wake.Set(ContextKeys.PipelineName, PipelinePresets.PocPreviewWakeName);

        (PocPreviewRun.Wakes(wake), PocPreviewRun.Wakes(sleep), PocPreviewRun.Settled(wake)).Should().Be((true, false, false));
        wake.Set(ContextKeys.PocPreviewSettled, "yes");
        PocPreviewRun.Settled(wake).Should().BeTrue();
    }

    [Fact]
    public async Task Failure_AFailedWake_LeavesThePreviewFailed_AFailedSleepChangesNothing()
    {
        var failure = new PocPreviewFailure(_store);

        (await failure.FailAsync(new PreviewId(70), wake: false, "no", default)).IsSuccess.Should().BeFalse();
        _store.Recorded.Should().BeEmpty();
        await failure.FailAsync(new PreviewId(70), wake: true, "no", default);
        _store.Recorded.Should().Equal(PocPreviewStates.Failed);
    }

    [Fact]
    public async Task Follow_WithoutArgo_IsReadyWhenHealthzAnswers()
    {
        var probe = new FakeAddressProbe { Status = _ => 200 };
        var target = PocRenderRig.Target();
        target.Argo = null;

        var (ready, sentence) = await Follow(probe, Mock.Of<IArgoCdClientFactory>()).WaitAsync(new PipelineContext(), PreviewRig.Subject(),
            target, PreviewRig.Plan(), null, PocsConfigTests.Sound(), null, default);

        (ready, sentence).Should().Be((true, sentence));
        probe.Probed.Should().Contain(new Uri("https://shop-preview.poc.example.internal/healthz"));
    }

    [Fact]
    public async Task Follow_ArgoRefusesTheToken_FallsBackToTheAddress_UntilTheWakeDeadline()
    {
        var argos = new Mock<IArgoCdClientFactory>();
        argos.Setup(a => a.Create(It.IsAny<PocArgoConfig>())).Throws(new ArgoCdException("401", isRefusal: true));

        var (ready, sentence) = await Follow(new FakeAddressProbe(), argos.Object).WaitAsync(new PipelineContext(), PreviewRig.Subject(),
            PocRenderRig.Target(), PreviewRig.Plan(), null, PocsConfigTests.Sound(), null, default);

        ready.Should().BeFalse();
        sentence.Should().Contain("did not come up within").And.Contain(PocPreviewConfig.WakeDeadlineSecondsKey);
    }

    private PocPreviewPlanner Planner() =>
        new(new PocPreviewPlace(_store), _branches, new PocPreviewImage(PreviewRig.DevImages()), new PocPreviewFrame(PreviewRig.Config(), DashboardAddressRig.None));

    private static PocPreviewFollow Follow(FakeAddressProbe probe, IArgoCdClientFactory argos)
    {
        var clock = new SkippingClock();
        var lines = new PocRolloutLines(Mock.Of<IEventPublisher>(), Mock.Of<IRunContextAccessor>(), NullLogger<PocRolloutLines>.Instance);
        return new PocPreviewFollow(argos, new PocRolloutWatch(new PocRolloutVerdict(), lines, clock, NullLogger<PocRolloutWatch>.Instance),
            new PocAddressWatch(probe, lines, clock), clock, NullLogger<PocPreviewFollow>.Instance);
    }

    private static PocBranchRead Folder(string version) =>
        new([new ReferenceSetFile(PocTemplateAppFiles.VersionFile, Encoding.UTF8.GetBytes(version + "\n"))], "head-1", null, null);

    private static PocSeeds Seeds(long? pocId) => new(pocId, null, "ann", false, null, []);
}
