using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: &lt;template_path&gt;/preview-chart as the GitOps repo holds it against what this codeably renders —
/// Install rewrites the files that are missing or differ (<see cref="StaleAsync"/>), Check template names them
/// (<see cref="CheckAsync"/>). The chart is codeably's, so an operator's edit is overwritten, never merged.
/// </summary>
public sealed class PocPreviewChartFiles(PocPreviewTemplate template)
{
    public const string CheckKey = "preview_chart";

    public static string Pattern(PocTargetConfig target) => PocPreviewTemplate.Chart(target) + "/";

    /// <summary>The chart files the tree lacks or holds in another text, at their repo paths; none without a gateway.</summary>
    public async Task<IReadOnlyList<RepoFile>> StaleAsync(IPocGitOpsTree tree, PocTargetConfig target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(target);
        if (!target.Gateway.IsSet) return [];
        var chart = PocPreviewTemplate.Chart(target);
        var stale = new List<RepoFile>();
        foreach (var file in template.RenderChart(target))
        {
            var path = $"{chart}/{file.Name}";
            if (await tree.TryReadFileAsync(path, ct) != file.Text) stale.Add(new RepoFile(path, file.Text));
        }
        return stale;
    }

    /// <summary>Check template's item: the preview chart is there and current, or which files a preview would miss.</summary>
    public async Task<PocTemplateCheckItem> CheckAsync(IPocGitOpsTree tree, PocTargetConfig target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        var chart = PocPreviewTemplate.Chart(target);
        if (!target.Gateway.IsSet)
            return new(CheckKey, false, $"{PocGatewayConfig.Key}.name and namespace are not both set, so Install writes no {chart}/ and no preview app can wake");
        var stale = await StaleAsync(tree, target, ct);
        return stale.Count == 0
            ? new(CheckKey, true, $"{chart}/ holds this codeably's preview chart")
            : new(CheckKey, false, $"{chart}/ is missing or outdated ({string.Join(", ", stale.Select(f => f.Path))}): run Install, or a preview wakes on the wrong chart");
    }

    /// <summary>Install's sentence when the target names no gateway, so the preview chart is not written.</summary>
    public static string NoGateway(PocTargetConfig target) =>
        $"{PocPreviewTemplate.Chart(target)}/ was not written: the preview's route needs {PocGatewayConfig.Key}.name and namespace of target '{target.Name}'.";
}
