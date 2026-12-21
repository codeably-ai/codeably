using System.Text.Json;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: codeably's own preview template and chart, embedded from Resources/PocPreviewTemplate and
/// Resources/PocPreviewChart — never the operator's app/ or chart/. <see cref="Render"/> is the preview's file template
/// (the Namespace and the Application poc-{app}-preview over &lt;template_path&gt;/preview-chart, its Argo CD names and the
/// dev container's limits filled, the render's placeholders left); <see cref="RenderChart"/> is the chart Install rewrites
/// on every run, its gateway filled. 2026-12-20-7534c: and the app's CODEABLY_DATA_URL, from the dashboard address (2026-12-21-4b12: <see cref="Dialogue.DashboardAddress"/>).
/// </summary>
public sealed class PocPreviewTemplate(PocYamlFill fill, PocsConfigSource? config = null, Dialogue.DashboardAddress? address = null)
{
    public const string ChartFolder = "preview-chart";
    public const string FileName = "preview.yaml";

    /// <summary>The chart's files: the embedded name, then the path in the chart folder.</summary>
    public static readonly IReadOnlyList<(string Resource, string Path)> ChartFiles =
    [
        ("Chart.yaml", "Chart.yaml"), ("values.yaml", "values.yaml"), ("deployment.yaml", "templates/deployment.yaml"),
        ("service.yaml", "templates/service.yaml"), ("httproute.yaml", "templates/httproute.yaml"),
    ];

    private const string Prefix = "AgentSmith.Application.Resources.";
    private const string DefaultArgoNamespace = "argocd";
    private const string DefaultArgoProject = "default"; // not a limit: the AppProject Argo CD ships with

    public static string Chart(PocTargetConfig target) => $"{target.TemplatePath.TrimEnd('/')}/{ChartFolder}";

    /// <summary>2026-12-10-110b: what the preview Application of <paramref name="target"/> reads when its chart is at
    /// <paramref name="source"/> — argo.repo_url, else the GitOps repository's URL; the chart folder; the branch. The one
    /// place this is decided: <see cref="Render"/> fills it, Check template shows it.</summary>
    public static PocPreviewSourceView Source(PocTargetConfig target, PocStarterSource source)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        return new PocPreviewSourceView(Or(target.Argo?.RepoUrl, source.RepoUrl), Chart(target), source.Branch);
    }

    /// <summary>The preview's file template for <paramref name="target"/>, the chart read at <paramref name="source"/>.
    /// 2026-12-14-666cd: <paramref name="appSecrets"/> the PoC secret names the app container reads from poc-secrets.</summary>
    public PocTemplateFile Render(PocTargetConfig target, PocStarterSource source, PocPreviewConfig preview, IReadOnlyList<string>? appSecrets = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(preview);
        var read = Source(target, source);
        var scalars = new Dictionary<string, string>
        {
            ["ARGO_NAMESPACE"] = Json(Or(target.Argo?.Namespace, DefaultArgoNamespace)),
            ["ARGO_PROJECT"] = Json(Or(target.Argo?.Project, DefaultArgoProject)),
            ["REPO_URL"] = Json(read.RepoUrl), ["CHART_PATH"] = Json(read.ChartPath),
            ["TARGET_REVISION"] = Json(read.Branch), ["SYNC_WAVE"] = Json(PocManifestNames.DeploymentWave),
            ["MEMORY_LIMIT"] = Json(preview.MemoryLimit), ["STORAGE_LIMIT"] = Json(preview.StorageLimit),
            ["APP_SECRETS"] = JsonSerializer.Serialize(appSecrets ?? []),
        };
        return new PocTemplateFile(FileName, fill.Fill(Text("PocPreviewTemplate." + FileName), scalars, Empty));
    }

    /// <summary>The chart's files, relative to &lt;template_path&gt;/preview-chart.</summary>
    public IReadOnlyList<PocTemplateFile> RenderChart(PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var scalars = new Dictionary<string, string>
        {
            ["MARKER"] = $"codeably: the preview chart of target {target.Name}, rewritten by every poc-target-install; edits do not last",
            ["GATEWAY_NAME"] = Json(target.Gateway.Name?.Trim() ?? string.Empty),
            ["GATEWAY_NAMESPACE"] = Json(target.Gateway.Namespace?.Trim() ?? string.Empty),
            // 2026-12-20-7534c: the data layer's base — the dashboard address, which serves /api; empty when none is set.
            ["DATA_URL"] = Json(config is null || address is null ? string.Empty : address.AddressOf(config.All().Dialogue) ?? string.Empty),
        };
        return ChartFiles.Select(f => new PocTemplateFile(f.Path, fill.Fill(Text("PocPreviewChart." + f.Resource), scalars, Empty))).ToList();
    }

    private static readonly IReadOnlyDictionary<string, string> Empty = new Dictionary<string, string>();

    private static string Or(string? value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();

    private static string Json(string value) => JsonSerializer.Serialize(value);

    private static string Text(string name)
    {
        using var stream = typeof(PocPreviewTemplate).Assembly.GetManifestResourceStream(Prefix + name)
            ?? throw new InvalidOperationException($"The preview template file '{name}' is not embedded");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().Replace("\r\n", "\n", StringComparison.Ordinal);
    }
}
