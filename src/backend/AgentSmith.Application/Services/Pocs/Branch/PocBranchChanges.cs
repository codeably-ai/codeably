using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-07-77d3c: the folder-only rule of a publish. The scans read the PoC's folder alone, so a published commit may
/// change nothing else: its diff against the PoC's published commit — or, before the first publish, against where the
/// branch left the default branch — touches only paths under the folder, except the build pipeline file when it equals the
/// default branch's copy (PocFolderWrite carries it onto every commit). Trees only (no rename detection), so no blob is
/// fetched. Answers the refusal, or null.
/// </summary>
public sealed class PocBranchChanges(PocGit git)
{
    public async Task<string?> RefusalAsync(
        ISandbox sandbox, PocBranchPlace place, string sha, string? published, string defaultHead, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(place);
        if (published == sha) return $"the commit {sha} is the one the PoC already runs; nothing changed on {place.Branch}";
        var baseSha = published ?? await git.RunAsync(sandbox, "Finding where the branch left the default branch", ["merge-base", defaultHead, sha], ct);
        var changed = await git.RunAsync(sandbox, $"Listing what {sha} changed", ["diff", "--no-renames", "--name-only", "-z", baseSha, sha], ct);
        var prefix = place.Folder.TrimEnd('/') + "/";
        foreach (var path in changed.Split('\0', StringSplitOptions.RemoveEmptyEntries).Where(p => !p.StartsWith(prefix, StringComparison.Ordinal)))
        {
            if (path == place.PipelinePath && await SameAsync(sandbox, path, sha, defaultHead, ct)) continue;
            return $"the commit {sha} changes '{path}', outside the PoC's folder {prefix}; a publish may change that folder only, because the scans read nothing else";
        }
        return null;
    }

    // Both trees hold the path as one blob of one mode; an absent path lists nothing. Trees only, so nothing is fetched.
    private async Task<bool> SameAsync(ISandbox sandbox, string path, string sha, string defaultHead, CancellationToken ct)
    {
        var ours = await git.RunAsync(sandbox, $"Reading '{path}' at {sha}", ["ls-tree", sha, "--", path], ct);
        var theirs = await git.RunAsync(sandbox, $"Reading '{path}' on the default branch", ["ls-tree", defaultHead, "--", path], ct);
        return ours.Length > 0 && ours == theirs;
    }
}
