using System.Text.Json;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: the default app template a target's install writes, embedded from Resources/PocAppTemplate.
/// 2026-12-01-ebf3c: one Gateway API starter — namespace, deployment, service and an HTTPRoute whose parentRefs are the
/// target's gateway (every value a JSON-quoted string, so it reads as written); requests and limits are fixed in the file.
/// The render-time placeholders stay in the files; once written, the files are the operator's. 2026-12-01-f674: the four
/// documents are one file, poc.yaml, the way a PoC's deployment is one file.
/// 2026-12-07-77d3c: every PoC is its own Argo CD Application — app/poc.yaml is the Namespace and an Application poc-{app}
/// in argo.namespace and argo.project, sync wave <see cref="PocManifestNames.DeploymentWave"/>, with the resources
/// finalizer, over &lt;template_path&gt;/chart at the GitOps branch, its helm values the render's placeholders; the chart
/// (Resources/PocAppChart: the Deployment, Service and HTTPRoute 'app' with the former starter's security context and
/// limits) carries the gateway as values.
/// 2026-12-21-0b32: the chart is codeably's guarded chart — its marker (<see cref="ChartMarker"/>) says so and Install keeps it
/// current (<see cref="PocGuardChartCheck"/>); a NetworkPolicy joins it, and gateway.peer is written as a value.
/// </summary>
public sealed class PocAppTemplateDefaults(PocYamlFill fill)
{
    public static readonly IReadOnlyList<string> Names = ["poc.yaml"];

    public const string ChartFolder = "chart";

    /// <summary>The chart's files: the embedded name, then the path in the chart folder.</summary>
    public static readonly IReadOnlyList<(string Resource, string Path)> ChartFiles =
    [
        ("Chart.yaml", "Chart.yaml"), ("values.yaml", "values.yaml"), ("deployment.yaml", "templates/deployment.yaml"),
        ("service.yaml", "templates/service.yaml"), ("httproute.yaml", "templates/httproute.yaml"),
        ("networkpolicy.yaml", "templates/networkpolicy.yaml"), // 2026-12-21-0b32
    ];

    /// <summary>2026-12-21-0b32: how every file of codeably's guarded chart begins; a chart whose Chart.yaml does not is the
    /// operator's.</summary>
    public const string ChartMarkerPrefix = "# codeably: the guarded poc chart of target ";

    public static string ChartMarker(PocTargetConfig target) =>
        $"{ChartMarkerPrefix[2..]}{target.Name}; codeably's, kept current by poc-target-install, your edits are overwritten";

    private const string DefaultArgoNamespace = "argocd";
    private const string DefaultArgoProject = "default"; // not a limit: the AppProject Argo CD ships with
    private const string Prefix = "AgentSmith.Application.Resources.";

    public static string Chart(PocTargetConfig target) => $"{target.TemplatePath.TrimEnd('/')}/{ChartFolder}";

    /// <summary>The app template's files, relative to &lt;template_path&gt;/app.</summary>
    public IReadOnlyList<PocTemplateFile> Render(PocTargetConfig target, PocStarterSource source)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        var argo = target.Argo;
        var scalars = Scalars(target);
        scalars["ARGO_NAMESPACE"] = Json(Or(argo?.Namespace, DefaultArgoNamespace));
        scalars["ARGO_PROJECT"] = Json(Or(argo?.Project, DefaultArgoProject));
        scalars["REPO_URL"] = Json(Or(argo?.RepoUrl, source.RepoUrl));
        scalars["CHART_PATH"] = Json(Chart(target));
        scalars["TARGET_REVISION"] = Json(source.Branch);
        scalars["SYNC_WAVE"] = Json(PocManifestNames.DeploymentWave);
        return Names.Select(name => new PocTemplateFile(name, fill.Fill(Text("PocAppTemplate." + name), scalars, Empty))).ToList();
    }

    /// <summary>2026-12-07-77d3c: the chart's files, relative to &lt;template_path&gt;/chart.</summary>
    public IReadOnlyList<PocTemplateFile> RenderChart(PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var scalars = Scalars(target);
        scalars["MARKER"] = ChartMarker(target); // 2026-12-21-0b32
        return ChartFiles.Select(f => new PocTemplateFile(f.Path, fill.Fill(Text("PocAppChart." + f.Resource), scalars, Empty))).ToList();
    }

    private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();

    private static Dictionary<string, string> Scalars(PocTargetConfig target) => new()
    {
        ["MARKER"] = $"codeably: poc app template of target {target.Name}, written by poc-target-install; on a target with a gateway Install rewrites it, your edits are overwritten",
        ["GATEWAY_NAME"] = Json(target.Gateway.Name?.Trim() ?? string.Empty),
        ["GATEWAY_NAMESPACE"] = Json(target.Gateway.Namespace?.Trim() ?? string.Empty),
        ["GATEWAY_PEER"] = Json(target.Gateway.PeerNamespace), // 2026-12-21-0b32
    };

    private static string Or(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static string Json(string value) => JsonSerializer.Serialize(value);

    private static string Text(string name)
    {
        using var stream = typeof(PocAppTemplateDefaults).Assembly.GetManifestResourceStream(Prefix + name)
            ?? throw new InvalidOperationException($"The app template file '{name}' is not embedded");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
