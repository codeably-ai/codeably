using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;
using YamlDotNet.Core;

namespace AgentSmith.Application.Services.Pocs.GitOps;

/// <summary>
/// 2026-12-01-ebf3c: Check template — the unsaved target's GitOps repo resolved against the saved repos and connections,
/// its template read at the default branch head and filled for an example PoC (<see cref="PocTemplateExample"/>) by the
/// render a deploy uses, then checked item by item (<see cref="PocTemplateChecklist"/>). 2026-12-01-f674: it answers the one file a
/// deploy would write, &lt;deploy_root&gt;/example.yaml, with the example's sealed document. Read-only. It never refuses: a
/// repo that does not resolve, a template that cannot be read or filled, or a host error answers no files and one ⚠
/// item saying why. 2026-12-01-d644a: the template is read from a sparse clone of the GitOps repo in a sandbox, so the
/// connection's token needs repository read access only, no API scope. 2026-12-02-a44d: it fills the template a second
/// time for the example without variables and answers that file too, so a key left out for want of variables shows.
/// 2026-12-07-77d3e: one more item names a missing or outdated &lt;template_path&gt;/preview-chart. 2026-12-21-0b32: and two
/// more — guard (<see cref="PocGuardChartCheck"/>: adopted, current, placeholders placed) and network_policy
/// (<see cref="PocNetworkPolicyProbe"/>).
/// </summary>
public sealed class PocTemplateCheck(
    PocsConfigSource config, PocTargetRepos repos, IPocGitOpsCheckout checkout, PocTemplateRead read, PocAppRender render,
    PocTemplateExample example, PocTemplateChecklist checklist, PocDeployFile file, PocSealedDocuments sealedDocuments,
    PocPreviewChartFiles previewChart, PocGuardChartCheck guardChart, PocNetworkPolicyProbe networkPolicy, ILogger<PocTemplateCheck> logger)
    : IPocTemplateCheck
{
    public const string WithoutVariablesKey = "without_variables";
    public const string WithoutVariablesSuffix = "(without variables)";

    public async Task<PocTemplateCheckReport> RunAsync(PocTemplateCheckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var target = request.Target;
        try
        {
            var all = config.All();
            var (repo, unresolved) = repos.GitOps(all, target);
            if (repo is null) return Broken(unresolved!);
            await using var tree = await checkout.OpenAsync(repo, target, [PocTemplateRead.Pattern(target), PocPreviewChartFiles.Pattern(target), PocAppTemplateDefaults.Chart(target) + "/"], cancellationToken);
            // 2026-12-10-110b: what the preview Application reads, from the repo and branch just opened.
            var preview = PocPreviewTemplate.Source(target, new PocStarterSource(repo.Url ?? string.Empty, tree.Branch));
            var (template, unreadable) = await read.ReadAsync(tree, target, all.Pocs.Gitops.MaxFolderFiles, cancellationToken);
            if (template is null) return Broken(unreadable!, preview);
            var input = example.For(target);
            var (rendered, refused) = render.Render(template, input);
            if (rendered is null) return Broken(refused!, preview);
            var text = file.Compose(input.Name, rendered.Documents, Sealed(input, rendered));
            IReadOnlyList<PocTemplateCheckItem> items = [.. checklist.Check(template, rendered, input, text), await previewChart.CheckAsync(tree, target, cancellationToken),
                await guardChart.CheckAsync(tree, target, template, all.Pocs.Gitops.MaxFolderFiles, cancellationToken), await networkPolicy.CheckAsync(target, cancellationToken)];
            var bare = example.WithoutVariables(target);
            var (renderedBare, refusedBare) = render.Render(template, bare);
            List<PocTemplateCheckFile> files = [new(target.DeployFile(input.Name), text)];
            if (renderedBare is null)
                return new(files, [.. items, new PocTemplateCheckItem(WithoutVariablesKey, false, $"A PoC without variables cannot be filled: {refusedBare}")], preview);
            files.Add(new($"{target.DeployFile(bare.Name)} {WithoutVariablesSuffix}", file.Compose(bare.Name, renderedBare.Documents, [])));
            return new(files, items, preview);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or YamlException or ArgumentException or IOException)
        {
            logger.LogInformation(ex, "The template of PoC target {Target} could not be checked", target.Name);
            return Broken(ex.Message);
        }
    }

    // 2026-12-01-6f93: a placed {sealed_variables} takes the example's ciphertext, and no SealedSecret is composed.
    private IReadOnlyList<YamlDotNet.RepresentationModel.YamlMappingNode> Sealed(PocRenderInput input, PocRendered rendered)
    {
        if (!rendered.Placements.HasSealed) return [.. input.Seal.Files.SelectMany(f => file.Documents(f.Content))];
        sealedDocuments.Placed(input.Seal, null, rendered.Placements);
        return [];
    }

    private static PocTemplateCheckReport Broken(string why, PocPreviewSourceView? preview = null) =>
        new([], [new PocTemplateCheckItem("template", false, $"The template could not be filled: {why}")], preview);
}
