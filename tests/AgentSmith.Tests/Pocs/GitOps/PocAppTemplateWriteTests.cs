using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>
/// 2026-12-07-77d3c: Install's starter — every PoC its own Argo CD Application over a chart Install writes beside it. app/
/// and chart/ are written independently, each only when empty; the gateway is needed only for the chart.
/// </summary>
public sealed class PocAppTemplateWriteTests
{
    private const string GitOpsUrl = "https://git.example.internal/platform/poc-gitops.git";
    private readonly FakeGitOpsBranch _branch = new();

    [Fact]
    public async Task WriteAsync_AnEmptyFolder_GetsTheApplicationStarterAndItsChart_TheRepoUrlFilledIn()
    {
        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);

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

        await Sut().WriteAsync(Repo(), target, new PocGitOpsConfig(), false, default);

        _branch.Files["poc-template/app/poc.yaml"].Should().Contain("repoURL: \"ssh://git@git.example.internal/platform/poc-gitops.git\"");
    }

    [Fact]
    public async Task WriteAsync_ANonEmptyAppFolder_IsUntouched_WhileAnEmptyChartFolderIsStillWritten()
    {
        _branch.Files["poc-template/app/mine.yaml"] = "kind: Application\n";

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);

        written.Should().BeTrue(said);
        _branch.Files.Keys.Where(k => k.StartsWith("poc-template/app/", StringComparison.Ordinal)).Should().Equal("poc-template/app/mine.yaml");
        _branch.Files.Should().ContainKey("poc-template/chart/templates/deployment.yaml");
    }

    [Fact]
    public async Task WriteAsync_BothFoldersHeld_WritesNothing_AndSaysSo()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/chart/Chart.yaml"]) = ("# mine\n", "# mine\n");
        HoldTheCurrentPreviewChart();

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);

        (written, said.Contains("nothing was written", StringComparison.Ordinal)).Should().Be((true, true));
        _branch.Writes.Should().BeEmpty();
    }

    // 2026-12-07-77d3e: the preview chart is codeably's — an edited or missing file is rewritten while app/ and chart/ stay.
    [Fact]
    public async Task WriteAsync_AnOutdatedPreviewChart_IsRewritten_WhileAppAndChartStay()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/chart/Chart.yaml"]) = ("# mine\n", "# mine\n");
        HoldTheCurrentPreviewChart();
        _branch.Files["poc-template/preview-chart/templates/deployment.yaml"] = "# edited\n";

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);

        written.Should().BeTrue(said);
        _branch.Writes.Should().ContainSingle().Which.Select(f => f.Path).Should().Equal("poc-template/preview-chart/templates/deployment.yaml");
        _branch.Files["poc-template/app/poc.yaml"].Should().Be("# mine\n");
        _branch.Files["poc-template/preview-chart/templates/deployment.yaml"].Should().Contain("readOnlyRootFilesystem: true");
    }

    [Fact]
    public async Task WriteAsync_NoGateway_SkipsThePreviewChart_AndSaysSo()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/chart/Chart.yaml"]) = ("# mine\n", "# mine\n");
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        var (written, said) = await Sut().WriteAsync(Repo(), target, new PocGitOpsConfig(), false, default);

        written.Should().BeTrue(said);
        said.Should().Contain("poc-template/preview-chart/ was not written").And.Contain(PocGatewayConfig.Key);
        _branch.Writes.Should().BeEmpty();
    }

    // 2026-12-21-0b32: adopt takes the chart — every file of codeably's, an operator's extra file deleted — and app/poc.yaml.
    [Fact]
    public async Task PocAppTemplateWrite_Adopt_ReplacesChart()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/app/mine.yaml"]) = ("# mine\n", "kind: Job\n");
        (_branch.Files["poc-template/chart/Chart.yaml"], _branch.Files["poc-template/chart/templates/ingress.yaml"]) = ("# mine\n", "kind: Ingress\n");

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), true, default);

        written.Should().BeTrue(said);
        _branch.Writes.Should().ContainSingle();
        _branch.Files.Should().NotContainKey("poc-template/chart/templates/ingress.yaml");
        _branch.Files["poc-template/chart/Chart.yaml"].Should().StartWith(PocAppTemplateDefaults.ChartMarkerPrefix);
        _branch.Files["poc-template/chart/templates/networkpolicy.yaml"].Should().Contain("kind: NetworkPolicy");
        _branch.Files["poc-template/app/poc.yaml"].Should().Contain("{guard_enabled}").And.Contain("{app_secrets}");
        _branch.Files["poc-template/app/mine.yaml"].Should().Be("kind: Job\n");
    }

    [Fact]
    public async Task PocAppTemplateWrite_NoAdopt_KeepsOperatorChart()
    {
        (_branch.Files["poc-template/app/poc.yaml"], _branch.Files["poc-template/chart/Chart.yaml"]) = ("# mine\n", "# mine\n");
        HoldTheCurrentPreviewChart();

        var (written, said) = await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);

        written.Should().BeTrue(said);
        _branch.Writes.Should().BeEmpty();
        _branch.Files["poc-template/chart/Chart.yaml"].Should().Be("# mine\n");
    }

    // 2026-12-21-0b32: an adopted chart is kept current like the preview chart — an edited file is rewritten without adopt.
    [Fact]
    public async Task WriteAsync_AnAdoptedChartEdited_IsRewritten_WithoutAdopt()
    {
        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);
        _branch.Files["poc-template/chart/templates/service.yaml"] = _branch.Files["poc-template/chart/templates/service.yaml"] + "# edited\n";

        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);

        _branch.Writes.Should().HaveCount(2);
        _branch.Writes[1].Select(f => f.Path).Should().Equal("poc-template/chart/templates/service.yaml");
    }

    [Fact]
    public async Task RefusalAsync_AdoptWithoutAGateway_NamesTheGateway()
    {
        _branch.Files["poc-template/chart/Chart.yaml"] = "# mine\n";
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        (await Sut().RefusalAsync(Repo(), target, 500, true, default)).Should().Contain("pocs.targets[].gateway.name and namespace");
    }

    private static readonly string[] PreviewChartPaths = [.. PocPreviewTemplate.ChartFiles.Select(f => "poc-template/preview-chart/" + f.Path)];

    private void HoldTheCurrentPreviewChart()
    {
        foreach (var file in new PocPreviewTemplate(new PocYamlFill()).RenderChart(Target()))
            _branch.Files["poc-template/preview-chart/" + file.Name] = file.Text;
    }

    // The chart probes the readiness path over HTTP when the Application sets one, and the port over TCP when it is empty.
    [Fact]
    public async Task WriteAsync_TheChart_ProbesTcpWhenTheReadinessPathIsEmpty()
    {
        await Sut().WriteAsync(Repo(), Target(), new PocGitOpsConfig(), false, default);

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

        var refusal = await Sut().RefusalAsync(Repo(), target, 500, false, default);

        refusal.Should().Contain("poc-template/chart/ is empty").And.Contain("pocs.targets[].gateway.name and namespace");
    }

    [Fact]
    public async Task RefusalAsync_AChartAlreadyThere_NeedsNoGateway()
    {
        _branch.Files["poc-template/chart/Chart.yaml"] = "# mine\n";
        var target = Target();
        target.Gateway = new PocGatewayConfig();

        (await Sut().RefusalAsync(Repo(), target, 500, false, default)).Should().BeNull();
    }

    private PocAppTemplateWrite Sut() => new(_branch, Defaults, new PocPreviewChartFiles(new PocPreviewTemplate(new PocYamlFill())),
        new PocGuardChartCheck(Defaults));

    private static readonly PocAppTemplateDefaults Defaults = new(new PocYamlFill());

    private static RepoConnection Repo() => new() { Name = "poc-gitops", Type = RepoType.GitLab, Url = GitOpsUrl };

    private static PocTargetConfig Target() => PocsConfigTests.Sound().Targets[0];
}
