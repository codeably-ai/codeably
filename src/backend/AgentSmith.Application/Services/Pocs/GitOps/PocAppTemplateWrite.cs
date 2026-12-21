using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-11-23-c81eb: puts the default app template into &lt;template_path&gt;/app/ of the target's GitOps repo in one
/// commit; once written the files are the operator's. 2026-11-30-6917: only into an EMPTY folder — the render fills every
/// file there, so topping up an operator's own template with the defaults it replaced would deploy them beside it. A
/// folder holding anything → nothing written, and that is said. 2026-12-01-ebf3c: the starter is the Gateway API set, so
/// an empty folder needs the target's gateway name and namespace; Install asks <see cref="StarterRefusalAsync"/> before it
/// writes anything. 2026-12-01-d644a: the folder is read from a sparse clone of the GitOps repo and the starter committed
/// with a plain push (<see cref="IPocGitOpsSession"/>), no host API; a refused push is said, not thrown. 2026-12-01-d644b: pushed
/// with the target's gitops_push_secret, which <see cref="RefusalAsync"/> proves with a dry-run push first.
/// 2026-12-07-77d3c: app/ and chart/ are listed and written independently — the starter (an Application over the chart)
/// into an empty app/, the chart into an empty chart/ whatever app/ holds — in one commit; the gateway is needed only for
/// the chart, so the refusal names a missing gateway when chart/ is empty. 2026-12-07-77d3e: &lt;template_path&gt;/preview-chart
/// is codeably's and rewritten in the same commit whenever a file is missing or differs; without a gateway it is skipped
/// with a sentence. 2026-12-21-0b32: the chart is codeably's guarded chart (<see cref="PocGuardChartCheck"/>).
/// 2026-12-21-7ca1: on a target with a gateway every Install takes the chart and app/poc.yaml, each file written only where
/// it differs, so a second Install writes nothing; a target without one keeps today's Install and its own chart.
/// </summary>
public sealed class PocAppTemplateWrite(
    IPocGitOpsCheckout checkout, PocAppTemplateDefaults defaults, PocPreviewChartFiles previewChart, PocGuardChartCheck guardChart)
{
    public async Task<(bool Written, string Sentence)> WriteAsync(
        RepoConnection repo, PocTargetConfig target, PocGitOpsConfig bounds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(bounds);
        await using var tree = await checkout.OpenAsync(repo, target, Patterns(target), ct);
        var app = await AppChangesAsync(tree, repo, target, bounds.MaxFolderFiles, ct);
        var chartChanges = await guardChart.ChangesAsync(tree, target, bounds.MaxFolderFiles, ct);
        if (chartChanges.Count > 0 && !target.Gateway.IsSet) return (false, NoGateway(repo, target, PocAppTemplateDefaults.Chart(target)));
        var preview = await previewChart.StaleAsync(tree, target, ct);
        var skipped = target.Gateway.IsSet ? "" : " " + PocPreviewChartFiles.NoGateway(target);
        var files = app.Concat(chartChanges).Concat(preview).ToList();
        if (files.Count == 0) return (true, Unchanged(repo, target, skipped));
        return await CommitAsync(tree, repo, target, bounds, files, Written(target, app.Count > 0, chartChanges.Count > 0, preview.Count > 0), skipped, ct);
    }

    private static async Task<(bool, string)> CommitAsync(IPocGitOpsSession tree, RepoConnection repo, PocTargetConfig target,
        PocGitOpsConfig bounds, List<RepoFile> files, string written, string skipped, CancellationToken ct)
    {
        try
        {
            var sha = await tree.CommitAsync(files, $"poc app template for target {target.Name}", PocTargetRepos.PushAs(repo, target), bounds.CommitAttempts, ct);
            return sha is null ? (true, Unchanged(repo, target, skipped)) // a rebase found the branch already holding the files
                : (true, $"The app template of target '{target.Name}' is commit {sha} in {repo.Name}:{written} ({files.Count} file(s)).{skipped}");
        }
        catch (Exception refused) when (refused is InvalidOperationException or MissingCredentialException)
        {
            return (false, $"The app template of target '{target.Name}' could not be written to {repo.Name}: {refused.Message}");
        }
    }

    private static string Unchanged(RepoConnection repo, PocTargetConfig target, string skipped) =>
        $"{repo.Name}:{PocTemplateRead.Folder(target)}/ already holds the app template, {PocAppTemplateDefaults.Chart(target)}/ its chart and {PocPreviewTemplate.Chart(target)}/ the preview chart; nothing was written.{skipped}";

    /// <summary>Why Install may write nothing, asked before it writes anything; null when it may. 2026-12-01-d644b: the push
    /// credential cannot push (a dry-run push, naming it). 2026-12-01-ebf3c: the chart folder is empty and there is no gateway.</summary>
    public async Task<string?> RefusalAsync(RepoConnection repo, PocTargetConfig target, int maxFiles, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        var chart = PocAppTemplateDefaults.Chart(target);
        await using var tree = await checkout.OpenAsync(repo, target, Patterns(target), ct);
        if (await PushRefusalAsync(tree, repo, target, ct) is { } refused) return refused;
        if (target.Gateway.IsSet) return null;
        return await IsEmptyAsync(tree, chart, maxFiles, ct) ? NoGateway(repo, target, chart) : null;
    }

    // 2026-12-21-7ca1: with a gateway each app template file that differs; without one the starter into an empty folder.
    private async Task<IReadOnlyList<RepoFile>> AppChangesAsync(
        IPocGitOpsTree tree, RepoConnection repo, PocTargetConfig target, int maxFiles, CancellationToken ct)
    {
        var folder = PocTemplateRead.Folder(target);
        if (!target.Gateway.IsSet && !await IsEmptyAsync(tree, folder, maxFiles, ct)) return [];
        var changes = new List<RepoFile>();
        foreach (var file in defaults.Render(target, new PocStarterSource(repo.Url ?? string.Empty, tree.Branch)))
            if (await tree.TryReadFileAsync($"{folder}/{file.Name}", ct) != file.Text) changes.Add(new RepoFile($"{folder}/{file.Name}", file.Text));
        return changes;
    }

    private static string[] Patterns(PocTargetConfig target) =>
        [PocTemplateRead.Pattern(target), PocAppTemplateDefaults.Chart(target) + "/", PocPreviewChartFiles.Pattern(target)];

    private static string Written(PocTargetConfig target, bool app, bool chart, bool preview) => string.Join(" and ", new[]
    {
        app ? $"{PocTemplateRead.Folder(target)}/" : null, chart ? $"{PocAppTemplateDefaults.Chart(target)}/" : null,
        preview ? PocPreviewChartFiles.Pattern(target) : null,
    }.OfType<string>());

    private static async Task<bool> IsEmptyAsync(IPocGitOpsTree tree, string folder, int maxFiles, CancellationToken ct) =>
        (await tree.ListFilesUnderAsync(folder, maxFiles, ct)).Files.Count == 0;

    private static async Task<string?> PushRefusalAsync(IPocGitOpsSession tree, RepoConnection repo, PocTargetConfig target, CancellationToken ct)
    {
        try
        {
            return await tree.PushRefusalAsync(PocTargetRepos.PushAs(repo, target), ct) is { } said ? Refused(repo, target, said) : null;
        }
        catch (MissingCredentialException missing)
        {
            return Refused(repo, target, missing.Message);
        }
    }

    private static string Refused(RepoConnection repo, PocTargetConfig target, string why) =>
        $"{PocTargetRepos.PushCredential(repo, target)} cannot push to {repo.Name}, so no PoC of target '{target.Name}' could be "
        + $"deployed; it needs write access to that repository (GitLab: write_repository). {why}";

    private static string NoGateway(RepoConnection repo, PocTargetConfig target, string folder) =>
        $"{repo.Name}:{folder}/ is empty, so Install would write codeably's guarded chart and its Gateway API route, but {PocGatewayConfig.Key}.name and namespace "
        + $"of target '{target.Name}' are not both set; set them. A chart of your own there is kept, but no PoC that signs people in is rendered on it.";
}
