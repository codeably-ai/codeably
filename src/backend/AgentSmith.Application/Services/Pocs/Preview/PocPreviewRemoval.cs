using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3f: a draft's preview removed — its file deleted from the target's GitOps repo when codeably wrote it, so
/// Argo CD prunes its Application and namespace, and the preview forgotten on the row. A removal the lifetime re-check
/// settled (the draft was extended or published meanwhile) does nothing. After the code review of PR #1132: it first takes
/// the preview gate for its own run, so no wake commits the file again after it is deleted; a preview run under way fails
/// the step, and the lifetime pass tries again once that run ended. 2026-12-21-5fc2: the file's deletion is shared with a
/// ticket branch preview's removal (<see cref="BranchPreviewRemoval"/>).
/// </summary>
public sealed class PocPreviewRemoval(
    PocPreviewRun run, PocTargetRepos repos, PocsConfigSource config, IPocGitOpsCheckout checkout, PocPreviewFile file, IPocPreviewStore store)
{
    public async Task<CommandResult> RemoveAsync(PocPreviewCommitContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Pipeline.TryGet<string>(ContextKeys.PocActSettled, out var settled) && !string.IsNullOrEmpty(settled))
            return CommandResult.Ok($"{settled}; the preview stays.");
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, ct);
        if (poc is null || target is null) return CommandResult.Fail(refused!);
        if (poc.PocId is not { } pocId) return CommandResult.Fail($"'{poc.Name}' is a ticket's preview; a draft's removal removes a PoC's.");
        var runId = context.Pipeline.TryGet<string>(ContextKeys.RunId, out var id) && !string.IsNullOrEmpty(id) ? id : null;
        if (runId is null) return CommandResult.Fail($"The preview of '{poc.Name}' is not removed: this run has no run id to take the preview gate with.");
        if (await store.ClaimForRunAsync(pocId, runId, Lifecycle.ActiveRunReaper.LeaseFreshFor, ct) is { } held)
            return CommandResult.Fail($"The preview of '{poc.Name}' is not removed: its preview run {held} is under way; the lifetime pass "
                + "removes the draft once that run has ended.");
        var (sha, problem) = await DeleteFileAsync(target, poc.Name, $"poc {poc.Name}: draft preview removed", ct);
        if (problem is not null) return CommandResult.Fail($"The preview of '{poc.Name}' is not removed: {problem}.");
        await store.ForgetAsync(pocId, ct);
        return CommandResult.Ok(sha is null ? $"No preview file of '{poc.Name}' to remove." : $"The preview of '{poc.Name}' is removed in commit {sha}.");
    }

    /// <summary>2026-12-21-5fc2: deletes the preview file of <paramref name="key"/> from <paramref name="target"/>'s GitOps
    /// repo when codeably wrote it, so Argo CD prunes its namespace; the commit, null when there was no such file, or why the
    /// repo could not be reached.</summary>
    public async Task<(string? Sha, string? Problem)> DeleteFileAsync(PocTargetConfig target, string key, string message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        var all = config.All();
        var (repo, noRepo) = repos.GitOps(all, target);
        if (repo is null) return (null, noRepo);
        var path = target.DeployFile(PocPreviewNames.File(key));
        await using var tree = await checkout.OpenAsync(repo, target, [path], ct);
        var current = await tree.TryReadFileAsync(path, ct);
        return current is not null && file.IsOurs(current, key)
            ? (await tree.CommitAsync([RepoFile.Deletion(path)], message, PocTargetRepos.PushAs(repo, target), all.Pocs.Gitops.CommitAttempts, ct), null)
            : (null, null);
    }
}
