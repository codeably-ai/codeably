using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: the guarded chart's security properties, read from its text with the guard on (<see cref="PocChartGuard"/>):
/// the guard alone reads POC_GUARD_KEY, the app container never names the guard's Secret nor takes a whole Secret, the
/// Service sends to the guard's port, and the NetworkPolicy admits only the gateway's namespace, only to the guard's port.
/// </summary>
public sealed class PocAppChartTests
{
    [Fact]
    public void PocAppChart_GatewayPeer_InPolicy()
    {
        var target = PocsConfigTests.Sound().Targets[0];
        target.Gateway.Peer = "edge-proxies";

        var policy = PocChartGuard.On(File(target, "templates/networkpolicy.yaml"));

        policy.Should().Contain("kind: NetworkPolicy").And.Contain("podSelector: {}").And.Contain("- Ingress")
            .And.Contain("kubernetes.io/metadata.name: {{ .Values.gateway.peer | quote }}").And.Contain("port: {{ .Values.guard.port }}");
        Count(policy, "- from:").Should().Be(1);
        Count(policy, "port: {{").Should().Be(1);
        policy.Should().NotContain("podSelector:\n").And.NotContain("ipBlock").And.NotContain(".Values.port");
        File(target, "values.yaml").Should().Contain("peer: \"edge-proxies\"");
        PocChartGuard.Off(File(target, "templates/networkpolicy.yaml")).Should().NotContain("kind:");
    }

    [Fact]
    public void PocAppChart_PeerUnset_IsTheGatewayNamespace() =>
        File(PocsConfigTests.Sound().Targets[0], "values.yaml").Should().Contain("peer: \"gateway-system\"");

    [Fact]
    public void PocAppChart_Guarded_TheAppContainerNeverReadsTheGuardKeyNorAWholeSecret()
    {
        var deployment = PocChartGuard.On(File(PocsConfigTests.Sound().Targets[0], "templates/deployment.yaml"));
        var app = deployment[deployment.IndexOf("        - name: app", StringComparison.Ordinal)..deployment.IndexOf("      volumes:", StringComparison.Ordinal)];

        app.Should().NotContain("POC_GUARD_KEY").And.NotContain(".Values.guard.secret").And.NotContain("secretRef:");
        app.Should().Contain("{{- range .Values.appSecrets }}").And.Contain("POC_SIGN_IN").And.Contain("CODEABLY_DATA_URL");
        var guard = deployment[deployment.IndexOf("        - name: guard", StringComparison.Ordinal)..deployment.IndexOf("        - name: app", StringComparison.Ordinal)];
        Count(deployment, "POC_GUARD_KEY").Should().Be(Count(guard, "POC_GUARD_KEY"));
        guard.Should().Contain("key: POC_GUARD_KEY").And.Contain("name: {{ .Values.guard.secret | quote }}").And.NotContain("envFrom");
    }

    [Fact]
    public void PocAppChart_GuardPublic_TheAppGetsNoSignInNorDataUrl()
    {
        var deployment = PocChartGuard.On(File(PocsConfigTests.Sound().Targets[0], "templates/deployment.yaml"));
        var publicOnly = deployment[deployment.IndexOf("{{- if not .Values.guard.public }}", StringComparison.Ordinal)..];

        publicOnly[..publicOnly.IndexOf("{{- end }}", StringComparison.Ordinal)].Should().Contain("POC_SIGN_IN").And.Contain("CODEABLY_DATA_URL");
    }

    [Fact]
    public void PocAppChart_Guarded_TheServiceTargetsTheGuardPort()
    {
        var target = PocsConfigTests.Sound().Targets[0];

        PocChartGuard.On(File(target, "templates/service.yaml")).Should().Contain("targetPort: {{ .Values.guard.port }}").And.NotContain(".Values.port");
        File(target, "values.yaml").Should().Contain($"\n  port: {PocGuardValues.Port}\n", "the render refuses an app on the port the chart gives the guard");
        var off = PocChartGuard.Off(File(target, "templates/service.yaml"));
        off[off.IndexOf('\n')..].Should().Contain("targetPort: {{ .Values.port }}").And.NotContain("guard");
    }

    [Fact]
    public void PocAppChart_GuardOffByDefault_AndEveryFileCarriesTheMarker()
    {
        var chart = new PocAppTemplateDefaults(new PocYamlFill()).RenderChart(PocsConfigTests.Sound().Targets[0]);

        chart.Single(f => f.Name == "values.yaml").Text.Should().Contain("guard:\n  enabled: false\n  public: false");
        chart.Should().OnlyContain(f => f.Text.StartsWith(PocAppTemplateDefaults.ChartMarkerPrefix, StringComparison.Ordinal));
    }

    private static string File(PocTargetConfig target, string path) =>
        new PocAppTemplateDefaults(new PocYamlFill()).RenderChart(target).Single(f => f.Name == path).Text;

    private static int Count(string text, string part) => (text.Length - text.Replace(part, string.Empty, StringComparison.Ordinal).Length) / part.Length;
}
