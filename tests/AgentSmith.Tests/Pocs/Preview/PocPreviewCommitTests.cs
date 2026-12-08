using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Tests.Pocs.GitOps;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: a preview commit writes &lt;deploy_root&gt;/&lt;key&gt;-preview.yaml alone, under its own header — the dev
/// image by digest, port 8080, the preview host and namespace, the plain environment as poc-config, the sealed secrets —
/// and records the preview waking or asleep; a file at that path codeably did not write is refused.
/// </summary>
public sealed class PocPreviewCommitTests
{
    private readonly FakeGitOpsBranch _branch = new();
    private readonly FakePreviewStore _store = new(PreviewRig.Subject());
    private readonly PocTargetConfig _target = PocRenderRig.Target();

    [Fact]
    public async Task Wake_CommitsOnlyThePreviewFile_WithTheDevImageAndItsHost_AndRecordsWaking()
    {
        var result = await Sut().RunAsync(Job(PreviewRig.Plan()), default);

        result.IsSuccess.Should().BeTrue(result.Message);
        var path = _target.DeployFile("shop-preview");
        _branch.Writes.Should().ContainSingle().Which.Select(f => f.Path).Should().Equal(path);
        _branch.Files[path].Should().StartWith(new PocPreviewFile().Header("shop"))
            .And.Contain(PreviewRig.Plan().Image).And.Contain("shop-preview.poc.example.internal").And.Contain("poc-shop-preview")
            .And.Contain("POC_DEV").And.Contain("kind: SealedSecret").And.Contain("8080");
        _store.Recorded.Should().Equal(PocPreviewStates.Waking);
        _store.Subject!.PreviewTemplateVersion.Should().Be(PreviewRig.Version);
    }

    [Fact]
    public async Task Sleep_CommitsZeroReplicas_AndRecordsAsleep()
    {
        await Sut().RunAsync(Job(PreviewRig.Plan()), default);

        var result = await Sut().RunAsync(Job(PreviewRig.Plan(replicas: 0, head: null)), default);

        result.Message.Should().Contain("asleep");
        _branch.Files[_target.DeployFile("shop-preview")].Should().Contain("replicas: 0");
        _store.Recorded.Should().Equal(PocPreviewStates.Waking, PocPreviewStates.Asleep);
    }

    [Fact]
    public async Task TheSameRender_CommitsNothing()
    {
        await Sut().RunAsync(Job(PreviewRig.Plan()), default);

        var again = await Sut().RunAsync(Job(PreviewRig.Plan()), default);

        again.Message.Should().Contain("nothing was committed");
        _branch.Writes.Should().ContainSingle();
    }

    [Fact]
    public async Task AFileCodeablyDidNotWrite_IsRefused()
    {
        _branch.Files[_target.DeployFile("shop-preview")] = "# mine\nkind: ConfigMap\n";

        var result = await Sut().RunAsync(Job(PreviewRig.Plan()), default);

        result.IsSuccess.Should().BeFalse();
        result.Message.Should().Contain("was not written by codeably");
        _branch.Writes.Should().BeEmpty();
        _store.Recorded.Should().BeEmpty();
    }

    private PocPreviewCommit Sut() =>
        new(_branch, new PocPreviewTemplate(new PocYamlFill()), PocRenderRig.Render(), new PocPreviewFile(),
            PocRenderRig.SealedDocuments(new PocDeployFile()), _store);

    private PocPreviewCommitJob Job(PocPreviewPlan plan) =>
        new(PreviewRig.Subject(), _target, new RepoConnection { Name = "poc-gitops", Type = RepoType.GitLab, Url = "https://git.example.internal/ops.git" },
            plan, PocRenderRig.Seal(secrets: true), new PocPreviewEnv().For(PreviewRig.Subject(), _target, plan, new PocPreviewConfig()),
            new PocPreviewConfig(), new PocGitOpsConfig());
}
