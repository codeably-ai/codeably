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
/// with a sentence. 2026-12-21-0b32: the chart is codeably's guarded chart (<see cref="PocGuardChartCheck"/>) — written into
/// an empty chart/ adopted, kept current while adopted, and taken over by Install with <c>adopt</c>, which also overwrites
/// app/poc.yaml in the same commit; an operator's chart is never touched without it.
/// </summary>
public sealed class PocAppTemplateWrite(
    IPocGitOpsCheckout checkout, PocAppTemplateDefaults defaults, PocPreviewChartFiles previewChart, PocGuardChartCheck guardChart)
{
    public async Task<(bool Written, string Sentence)> WriteAsync(
        RepoConnection repo, PocTargetConfig target, PocGitOpsConfig bounds, bool adopt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(bounds);
        var (folder, chart) = (PocTemplateRead.Folder(target), PocAppTemplateDefaults.Chart(target));
        await using var tree = await checkout.OpenAsync(repo, target, Patterns(target), ct);
        var writeApp = adopt || await IsEmptyAsync(tree, folder, bounds.MaxFolderFiles, ct);
        var chartChanges = await guardChart.ChangesAsync(tree, target, adopt, bounds.MaxFolderFiles, ct);
        var writeChart = chartChanges.Count > 0;
        if (writeChart && !target.Gateway.IsSet) return (false, NoGateway(repo, target, chart));
        var preview = await previewChart.StaleAsync(tree, target, ct);
        var skipped = target.Gateway.IsSet ? "" : " " + PocPreviewChartFiles.NoGateway(target);
        if (!writeApp && !writeChart && preview.Count == 0)
            return (true, $"{repo.Name}:{folder}/ already holds the app template, {chart}/ its chart and {PocPreviewTemplate.Chart(target)}/ the preview chart; nothing was written.{skipped}");
        var files = Files(repo, target, tree.Branch, writeApp).Concat(chartChanges).Concat(preview).ToList();
        var written = Written(target, writeApp, writeChart, preview.Count > 0);
        try
        {
            var sha = await tree.CommitAsync(files, $"poc app template for target {target.Name}", PocTargetRepos.PushAs(repo, target), bounds.CommitAttempts, ct);
            return (true, $"The app template of target '{target.Name}' is commit {sha} in {repo.Name}:{written} ({files.Count} file(s)).{skipped}");
        }
        catch (Exception refused) when (refused is InvalidOperationException or MissingCredentialException)
        {
            return (false, $"The app template of target '{target.Name}' could not be written to {repo.Name}: {refused.Message}");
        }
    }

    /// <summary>Why Install may write nothing, asked before it writes anything; null when it may. 2026-12-01-d644b: the GitOps
    /// push credential cannot push (a dry-run push, naming which credential failed). 2026-12-01-ebf3c: the folder is empty
    /// and the target names no gateway.</summary>
    public async Task<string?> RefusalAsync(RepoConnection repo, PocTargetConfig target, int maxFiles, bool adopt, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(target);
        var chart = PocAppTemplateDefaults.Chart(target);
        await using var tree = await checkout.OpenAsync(repo, target, Patterns(target), ct);
        if (await PushRefusalAsync(tree, repo, target, ct) is { } refused) return refused;
        if (target.Gateway.IsSet) return null;
        return adopt || await IsEmptyAsync(tree, chart, maxFiles, ct) ? NoGateway(repo, target, chart) : null;
    }

    private List<RepoFile> Files(RepoConnection repo, PocTargetConfig target, string branch, bool writeApp)
    {
        var folder = PocTemplateRead.Folder(target);
        return writeApp
            ? [.. defaults.Render(target, new PocStarterSource(repo.Url ?? string.Empty, branch)).Select(f => new RepoFile($"{folder}/{f.Name}", f.Text))]
            : [];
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
        $"{repo.Name}:{folder}/ is empty, so Install would write the starter chart and its Gateway API route, but {PocGatewayConfig.Key}.name and "
        + $"namespace of target '{target.Name}' are not both set; set them, or put your own chart there first.";
}
