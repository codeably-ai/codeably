using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-21-0b32: &lt;template_path&gt;/chart as codeably's guarded chart. It is ADOPTED when its Chart.yaml begins with
/// codeably's marker (<see cref="PocAppTemplateDefaults.ChartMarkerPrefix"/>) — written so by Install into an empty folder
/// or by Install with adopt; any other chart is the operator's and is never touched without adopt. It is CURRENT when every
/// file equals this codeably's render and no other file is there. The guard HOLDS when it is adopted and current and the app
/// template places every guard placeholder and no {sealed_variables} (whose map would not reach the guard's Secret).
/// </summary>
public sealed class PocGuardChartCheck(PocAppTemplateDefaults defaults)
{
    public const string CheckKey = "guard";

    /// <summary>The chart changes Install commits: everything when adopting or when the folder is empty, the stale and
    /// foreign files of an adopted chart, nothing for an operator's chart.</summary>
    public async Task<IReadOnlyList<RepoFile>> ChangesAsync(IPocGitOpsTree tree, PocTargetConfig target, bool adopt, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(target);
        var listed = (await tree.ListFilesUnderAsync(PocAppTemplateDefaults.Chart(target), maxFiles, ct)).Files;
        if (!adopt && listed.Count > 0 && !await IsAdoptedAsync(tree, target, ct)) return [];
        return await StaleAsync(tree, target, listed, ct);
    }

    /// <summary>Why a guard cannot be rendered on this target's chart and template; null when it holds.</summary>
    public async Task<string?> RefusalAsync(IPocGitOpsTree tree, PocTargetConfig target, PocTemplate template, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(template);
        var chart = PocAppTemplateDefaults.Chart(target);
        if (!await IsAdoptedAsync(tree, target, ct)) return $"{chart}/ is not codeably's guarded chart (its Chart.yaml lacks codeably's marker)";
        var stale = await StaleAsync(tree, target, (await tree.ListFilesUnderAsync(chart, maxFiles, ct)).Files, ct);
        if (stale.Count > 0) return $"{chart}/ is codeably's but outdated or edited ({string.Join(", ", stale.Select(f => f.Path))})";
        var text = string.Concat(template.Files.Select(f => f.Text));
        if (PocPlaceholders.Guard.Where(p => !text.Contains(p, StringComparison.Ordinal)).ToList() is { Count: > 0 } missing)
            return $"{PocTemplateRead.Folder(target)}/ does not place {string.Join(", ", missing)}";
        return text.Contains(PocPlaceholders.SealedVariables, StringComparison.Ordinal)
            ? $"{PocTemplateRead.Folder(target)}/ places {PocPlaceholders.SealedVariables}, which the guarded chart does not read"
            : null;
    }

    /// <summary>Check template's item guard: whether a PoC that signs people in can be rendered on this target.</summary>
    public async Task<PocTemplateCheckItem> CheckAsync(IPocGitOpsTree tree, PocTargetConfig target, PocTemplate template, int maxFiles, CancellationToken ct)
    {
        var refused = await RefusalAsync(tree, target, template, maxFiles, ct);
        return refused is null
            ? new(CheckKey, true, $"{PocAppTemplateDefaults.Chart(target)}/ is this codeably's guarded chart: a PoC that signs people in is rendered behind its guard")
            : new(CheckKey, false, $"{refused}; a PoC that signs people in is not rendered until a pocs.admin adopts the chart (PoC targets → Adopt chart)");
    }

    private async Task<bool> IsAdoptedAsync(IPocGitOpsTree tree, PocTargetConfig target, CancellationToken ct) =>
        await tree.TryReadFileAsync($"{PocAppTemplateDefaults.Chart(target)}/Chart.yaml", ct) is { } text
        && text.StartsWith(PocAppTemplateDefaults.ChartMarkerPrefix, StringComparison.Ordinal);

    // Every file that is missing or differs, and every file of the folder codeably's chart does not hold, deleted.
    private async Task<IReadOnlyList<RepoFile>> StaleAsync(IPocGitOpsTree tree, PocTargetConfig target, IReadOnlyList<string> listed, CancellationToken ct)
    {
        var chart = PocAppTemplateDefaults.Chart(target);
        var stale = new List<RepoFile>();
        var ours = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in defaults.RenderChart(target))
        {
            var path = $"{chart}/{file.Name}";
            ours.Add(path);
            if (await tree.TryReadFileAsync(path, ct) != file.Text) stale.Add(new RepoFile(path, file.Text));
        }
        stale.AddRange(listed.Where(p => !ours.Contains(p)).Order(StringComparer.Ordinal).Select(RepoFile.Deletion));
        return stale;
    }
}
