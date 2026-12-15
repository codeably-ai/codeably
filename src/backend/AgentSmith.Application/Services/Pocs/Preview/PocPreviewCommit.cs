using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: renders a preview's file from codeably's own template (<see cref="PocPreviewTemplate"/>, never the
/// operator's) with the render a PoC uses — its placeholders filled, the ConfigMap poc-config generated in the preview's
/// namespace — composes it under the preview's own header with the sealed documents (a sleep keeps the ones the file holds)
/// and commits &lt;deploy_root&gt;/&lt;key&gt;-preview.yaml alone, then records the preview waking or asleep. The PoC's own
/// file, row, desired state and seal fingerprint are never read or written. A file at that path codeably did not write is
/// refused. 2026-12-14-666cd: the app container reads the PoC secrets the wake sealed (appSecrets), and the render recorded
/// carries the variables stamp the seal took.
/// </summary>
public sealed class PocPreviewCommit(
    IPocGitOpsCheckout checkout, PocPreviewTemplate template, PocAppRender render, PocPreviewFile file,
    PocSealedDocuments sealedDocuments, IPocPreviewStore store)
{
    public const int Port = 8080; // not a limit: the port poc-template-dev listens on (Dockerfile.dev)
    public const string Readiness = "/healthz";

    public async Task<CommandResult> RunAsync(PocPreviewCommitJob job, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(job);
        var (key, path) = (job.Poc.Name, job.Target.DeployFile(PocPreviewNames.File(job.Poc.Name)));
        await using var tree = await checkout.OpenAsync(job.Repo, job.Target, [path], ct);
        var source = new PocStarterSource(job.Repo.Url ?? string.Empty, tree.Branch);
        var (rendered, refused) = render.Render(new PocTemplate([template.Render(job.Target, source, job.Preview, job.Variables?.AppSecrets ?? [])], []), Input(job));
        if (rendered is null) return CommandResult.Fail($"The preview of '{key}' was not rendered: {refused}.");
        var current = await tree.TryReadFileAsync(path, ct);
        if (current is not null && !file.IsOurs(current, key))
            return CommandResult.Fail($"{path} is on the branch and was not written by codeably (its first line is not '{file.Header(key)}'); "
                + "a preview's file is codeably's alone, so move or delete that file.");
        var (documents, _) = await sealedDocuments.ResolveAsync(tree, job.Seal, current, null, rendered.Placements, ct);
        var content = file.Compose(key, rendered.Documents, documents);
        var verb = job.Plan.Wakes ? "awake" : "asleep";
        var sha = content == current ? null
            : await tree.CommitAsync([new RepoFile(path, content)], $"poc {key}: preview {verb}", PocTargetRepos.PushAs(job.Repo, job.Target),
                job.Bounds.CommitAttempts, ct);
        await store.RecordAsync(job.Poc.PocId, job.Plan.Wakes ? PocPreviewStates.Waking : PocPreviewStates.Asleep, job.Plan.TemplateVersion, ct);
        if (job.Plan.Wakes)
            await store.RecordRenderedAsync(job.Poc.PocId,
                PocPreviewFrame.Rendered(job.Plan.Host, job.Plan.FrameAncestors, job.Variables?.Stamp ?? string.Empty), ct);
        return CommandResult.Ok(sha is null
            ? $"The file {path} already holds the preview of '{key}' {verb}; nothing was committed."
            : $"The preview of '{key}' is {verb} in commit {sha} ({job.Repo.Name}:{path}), {job.Plan.Replicas} replica(s).");
    }

    private static PocRenderInput Input(PocPreviewCommitJob job) =>
        new(job.Poc.Name, job.Plan.Namespace, job.Plan.Host, Port, job.Plan.Image,
            new PocDesiredState(job.Plan.Replicas, 0, job.Plan.Digest, Readiness), job.Target, job.Seal, job.Env);
}
