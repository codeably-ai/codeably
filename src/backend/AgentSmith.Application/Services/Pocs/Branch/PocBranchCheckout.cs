using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-07-77d3c: a sparse, blob-less clone of the target's source repo narrowed to the PoC's folder (and the pipeline
/// file), the PoC's branch fetched — trees and commits only, the blobs stay on the host — and the revision's commit
/// resolved: the one named, which must be on the branch, or the branch head. <see cref="CheckOutAsync"/> then fetches the
/// folder's blobs in one go. Answers the default head and the resolved commit, or why the commit is not the PoC's.
/// </summary>
public sealed class PocBranchCheckout(PocSparseCheckout clone, PocGit git)
{
    private const int NotAnAncestor = 1; // not a limit: git merge-base --is-ancestor's answer for "no"

    public async Task<(string DefaultHead, string? Sha, string? Refusal)> OpenAsync(
        ISandbox sandbox, PocBranchPlace place, string? commit, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(place);
        string[] patterns = place.PipelinePath is { } pipeline ? [$"/{place.Folder}/", $"/{pipeline}"] : [$"/{place.Folder}/"];
        var defaultHead = await clone.CloneAsync(sandbox, place.Repo, patterns, ct);
        await git.RunAsync(sandbox, $"Fetching '{place.Branch}'", ["fetch", "-q", "origin", $"refs/heads/{place.Branch}"], ct, place.Repo);
        var head = await git.RunAsync(sandbox, $"Reading the head of '{place.Branch}'", ["rev-parse", "FETCH_HEAD"], ct);
        if (commit is null) return (defaultHead, head, null);
        var (exit, said) = await git.ExitAsync(sandbox, ["merge-base", "--is-ancestor", commit, head], ct);
        if (exit == 0) return (defaultHead, await git.RunAsync(sandbox, $"Reading {commit}", ["rev-parse", commit + "^{commit}"], ct), null);
        return exit == NotAnAncestor || said.Contains("Not a valid", StringComparison.OrdinalIgnoreCase) || said.Contains("bad object", StringComparison.OrdinalIgnoreCase)
            ? (defaultHead, null, $"the commit {commit} is not on the PoC's branch {place.Branch}")
            : throw new InvalidOperationException($"Asking whether {commit} is on '{place.Branch}' failed (exit {exit}): {said}");
    }

    /// <summary>The folder at <paramref name="sha"/> into the work tree; the blob-less clone fetches its blobs at once.</summary>
    public Task CheckOutAsync(ISandbox sandbox, PocBranchPlace place, string sha, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(place);
        return git.RunAsync(sandbox, $"Checking out {sha}", ["checkout", "-q", "--detach", sha], ct, place.Repo);
    }
}
