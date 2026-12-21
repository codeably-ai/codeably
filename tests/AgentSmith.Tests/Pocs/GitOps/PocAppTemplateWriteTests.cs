using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>
/// 2026-12-07-77d3c: Install's starter — every PoC its own Argo CD Application over a chart Install writes beside it. app/
/// and chart/ are written independently, each only when empty; the gateway is needed only for the chart. 2026-12-21-7ca1: on
/// a target with a gateway every Install takes codeably's chart and app/poc.yaml, each file only where it differs.
/// </summary>
public sealed class PocAppTemplateWriteTests
{
    private const string GitOpsUrl = "https://git.example.internal/platform/poc-gitops.git";
    private readonly FakeGitOpsBranch _branch = new();

    [Fact]
    public async Task WriteAsync_AnEmptyFolder_GetsTheApplicationStarterAndItsChart_TheRepoUrlFilledIn()
    {
        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        written.Should().BeTrue(said);
        _branch.Files.Keys.Should().BeEquivalentTo(["poc-template/app/poc.yaml", "poc-template/chart/Chart.yaml", "poc-template/chart/values.yaml",
            "poc-template/chart/templates/deployment.yaml", "poc-template/chart/templates/service.yaml", "poc-template/chart/templates/httproute.yaml",
            "poc-template/chart/templates/networkpolicy.yaml", .. PreviewChartPaths]); // 2026-12-21-0b32
        _branch.Files["poc-template/app/poc.yaml"].Should().Contain("kind: Application").And.Contain($"repoURL: \"{GitOpsUrl}\"")
            .And.Contain("path: \"poc-template/chart\"").And.Contain("targetRevision: \"main\"").And.Contain("project: \"pocs\"")
            .And.Contain("namespace: \"argocd\"").And.Contain("resources-finalizer.argocd.argoproj.io").And.Contain("argocd.argoproj.io/sync-wave: \"1\"");
        _branch.Opened.Should().ContainSingle().Which.Should().Equal("poc-template/app/", "poc-template/chart/", "poc-template/preview-chart/");
    }

    [Fact]
    public async Task WriteAsync_ArgoRepoUrl_IsTheApplicationsSource()
    {
        var target = Target();
        target.Argo!.RepoUrl = "ssh://git@git.example.internal/platform/poc-gitops.git";

        await Sut().WriteAsync(Repo(), target, new PocGitOpsConfig(), default);

        _branch.Files["poc-template/app/poc.yaml"].Should().Contain("repoURL: \"ssh://git@git.example.internal/platform/poc-gitops.git\"");
    }

    [Fact]
    public async Task WriteAsync_ANonEmptyAppFolderWithoutAGateway_IsUntouched_WhileTheChartIsThere()
    {
        _branch.Files["poc-template/app/mine.yaml"] = "kind: Application\n";
        _branch.Files["poc-template/chart/Chart.yaml"] = "# mine\n";
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        var (written, said) = await Sut().WriteAsync(Repo(), target, new PocGitOpsConfig(), default);

        written.Should().BeTrue(said);
        _branch.Files.Keys.Where(k => k.StartsWith("poc-template/app/", StringComparison.Ordinal)).Should().Equal("poc-template/app/mine.yaml");
        _branch.Files["poc-template/chart/Chart.yaml"].Should().Be("# mine\n");
    }

    // 2026-12-21-7ca1: on a target with a gateway poc.yaml joins an operator's other file, which stays and deploys beside it.
    [Fact]
    public async Task WriteAsync_ANonEmptyAppFolder_GetsPocYamlBesideTheOperatorsFile()
    {
        _branch.Files["poc-template/app/mine.yaml"] = "kind: Application\n";

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        written.Should().BeTrue(said);
        _branch.Files.Keys.Where(k => k.StartsWith("poc-template/app/", StringComparison.Ordinal))
            .Should().BeEquivalentTo("poc-template/app/mine.yaml", "poc-template/app/poc.yaml");
        _branch.Files.Should().ContainKey("poc-template/chart/templates/deployment.yaml");
    }

    [Fact]
    public async Task Install_Twice_SecondWritesNothing()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/chart/Chart.yaml"]) = ("# mine\n", "# mine\n");
        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        (written, said.Contains("nothing was written", StringComparison.Ordinal)).Should().Be((true, true));
        _branch.Writes.Should().ContainSingle();
    }

    // 2026-12-07-77d3e: the preview chart is codeably's — an edited or missing file is rewritten while app/ and chart/ stay.
    [Fact]
    public async Task WriteAsync_AnOutdatedPreviewChart_IsRewritten_WhileAppAndChartStay()
    {
        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);
        var app = _branch.Files["poc-template/app/poc.yaml"];
        _branch.Files["poc-template/preview-chart/templates/deployment.yaml"] = "# edited\n";

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        written.Should().BeTrue(said);
        _branch.Writes[1].Select(f => f.Path).Should().Equal("poc-template/preview-chart/templates/deployment.yaml");
        _branch.Files["poc-template/app/poc.yaml"].Should().Be(app);
        _branch.Files["poc-template/preview-chart/templates/deployment.yaml"].Should().Contain("readOnlyRootFilesystem: true");
    }

    [Fact]
    public async Task WriteAsync_NoGateway_SkipsThePreviewChart_AndSaysSo()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/chart/Chart.yaml"]) = ("# mine\n", "# mine\n");
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        var (written, said) = await Sut().WriteAsync(Repo(), target, new PocGitOpsConfig(), default);

        written.Should().BeTrue(said);
        said.Should().Contain("poc-template/preview-chart/ was not written").And.Contain(PocGatewayConfig.Key);
        _branch.Writes.Should().BeEmpty();
    }

    // 2026-12-21-7ca1: Install takes the chart — every file of codeably's, an operator's extra file deleted — and app/poc.yaml.
    [Fact]
    public async Task PocAppTemplateWrite_OperatorChart_InstallReplacesIt()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/app/mine.yaml"]) = ("# mine\n", "kind: Job\n");
        (_branch.Files["poc-template/chart/Chart.yaml"], _branch.Files["poc-template/chart/templates/ingress.yaml"]) = ("# mine\n", "kind: Ingress\n");

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        written.Should().BeTrue(said);
        _branch.Writes.Should().ContainSingle();
        _branch.Files.Should().NotContainKey("poc-template/chart/templates/ingress.yaml");
        _branch.Files["poc-template/chart/Chart.yaml"].Should().StartWith(PocAppTemplateDefaults.ChartMarkerPrefix);
        _branch.Files["poc-template/chart/templates/networkpolicy.yaml"].Should().Contain("kind: NetworkPolicy");
        _branch.Files["poc-template/app/poc.yaml"].Should().Contain("{guard_enabled}").And.Contain("{app_secrets}");
        _branch.Files["poc-template/app/mine.yaml"].Should().Be("kind: Job\n");
    }

    [Fact]
    public async Task PocAppTemplateWrite_OperatorChartWithoutAGateway_IsKept()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/chart/Chart.yaml"]) = ("# mine\n", "# mine\n");
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        var (written, said) = await Sut().WriteAsync(Repo(), target, new PocGitOpsConfig(), default);

        written.Should().BeTrue(said);
        _branch.Writes.Should().BeEmpty();
        _branch.Files["poc-template/chart/Chart.yaml"].Should().Be("# mine\n");
    }

    // 2026-12-21-0b32: codeably's chart is kept current like the preview chart — an edited file is rewritten.
    [Fact]
    public async Task WriteAsync_CodeablysChartEdited_IsRewritten()
    {
        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);
        _branch.Files["poc-template/chart/templates/service.yaml"] = _branch.Files["poc-template/chart/templates/service.yaml"] + "# edited\n";

        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        _branch.Writes.Should().HaveCount(2);
        _branch.Writes[1].Select(f => f.Path).Should().Equal("poc-template/chart/templates/service.yaml");
    }

    private static readonly string[] PreviewChartPaths = [.. PocPreviewTemplate.ChartFiles.Select(f => "poc-template/preview-chart/" + f.Path)];

    // The chart probes the readiness path over HTTP when the Application sets one, and the port over TCP when it is empty.
    [Fact]
    public async Task WriteAsync_TheChart_ProbesTcpWhenTheReadinessPathIsEmpty()
    {
        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);

        var deployment = _branch.Files["poc-template/chart/templates/deployment.yaml"];
        deployment.Should().Contain("{{- if .Values.readinessPath }}").And.Contain("httpGet:").And.Contain("{{- else }}").And.Contain("tcpSocket:");
        deployment.Should().Contain("runAsNonRoot: true").And.Contain("readOnlyRootFilesystem: true").And.Contain("ephemeral-storage: \"256Mi\"");
        _branch.Files["poc-template/chart/values.yaml"].Should().Contain("readinessPath: \"\"").And.Contain("name: \"poc-gateway\"");
    }

    [Fact]
    public async Task RefusalAsync_AnEmptyChartFolderWithoutAGateway_NamesTheGateway_EvenWhenAppHoldsATemplate()
    {
        _branch.Files["poc-template/app/mine.yaml"] = "kind: Application\n";
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        var refusal = await Sut().RefusalAsync(Repo(), target, 500, default);

        refusal.Should().Contain("poc-template/chart/ is empty").And.Contain("pocs.targets[].gateway.name and namespace");
    }

    [Fact]
    public async Task WriteAsync_CodeablyChartGatewayRemoved_SaysItCannotRenew()
    {
        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), default);
        _branch.Files["poc-template/chart/values.yaml"] += "# out of date\n";
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        var (written, said) = await Sut().WriteAsync(Repo(), target, new PocGitOpsConfig(), default);

        written.Should().BeFalse();
        said.Should().Contain("holds codeably's guarded chart").And.Contain("no longer both set").And.NotContain("is empty");
    }

    [Fact]
    public async Task RefusalAsync_OperatorChartNoGateway_Passes()
    {
        _branch.Files["poc-template/chart/Chart.yaml"] = "# mine\n";
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        (await Sut().RefusalAsync(Repo(), target, 500, default)).Should().BeNull();
    }

    private PocAppTemplateWrite Sut() => new(_branch, Defaults, new PocPreviewChartFiles(new PocPreviewTemplate(new PocYamlFill())),
        new PocGuardChartCheck(Defaults));

    private static readonly PocAppTemplateDefaults Defaults = new(new PocYamlFill());

    private static RepoConnection Repo() => new() { Name = "poc-gitops", Type = RepoType.GitLab, Url = GitOpsUrl };

    private static PocTargetConfig Target() => PocsConfigTests.Sound().Targets[0];
}
