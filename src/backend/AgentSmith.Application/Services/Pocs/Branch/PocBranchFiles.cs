using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>
/// 2026-12-07-77d3c: a branch revision's files, read from git in a fresh no-secret sandbox (<see cref="PocGitSandbox"/>):
/// the commit resolved on the PoC's branch, the folder's kinds and count held to an upload's bounds, its blobs checked out in
/// one fetch (2026-12-17-5712), its sizes held to the bounds, then read as bytes. <see cref="AdmitAsync"/> is the intake's
/// read — it resolves the head when no commit is named and holds the commit to the folder-only rule first; <see cref="ReadAsync"/> re-reads a commit the intake admitted. A git error is a
/// failure naming it, never a refusal.
/// </summary>
public sealed class PocBranchFiles(
    PocBranchPlaces places, PocGitSandbox sandboxes, PocBranchCheckout checkout, PocBranchChanges changes, PocBranchTree tree,
    PocBranchBytes bytes) : IPocBranchFiles
{
    public Task<PocBranchRead> AdmitAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(revision);
        return ResolvedAsync(revision, revision.CommitSha, limits, ct, (place, sandbox, sha, defaultHead) =>
            changes.RefusalAsync(sandbox, place, sha, revision.PublishedCommitSha, defaultHead, ct));
    }

    public Task<PocBranchRead> ReadAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(revision);
        ArgumentException.ThrowIfNullOrWhiteSpace(revision.CommitSha);
        return ResolvedAsync(revision, revision.CommitSha, limits, ct, (_, _, _, _) => Task.FromResult<string?>(null));
    }

    public Task<PocBranchRead> HeadAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(revision);
        return ResolvedAsync(revision, null, limits, ct, (_, _, _, _) => Task.FromResult<string?>(null));
    }

    private Task<PocBranchRead> ResolvedAsync(
        PocBranchRevision revision, string? commit, PocArchiveLimits limits, CancellationToken ct,
        Func<PocBranchPlace, ISandbox, string, string, Task<string?>> rule)
    {
        var (place, problem) = places.Resolve(revision.Target, revision.Branch, revision.Folder, revision.Repo);
        return place is null
            ? Task.FromResult(PocBranchRead.Failed(problem!))
            : ReadAsync(place, commit, limits, ct, (sandbox, sha, defaultHead) => rule(place, sandbox, sha, defaultHead));
    }

    private async Task<PocBranchRead> ReadAsync(
        PocBranchPlace place, string? commit, PocArchiveLimits limits, CancellationToken ct, Func<ISandbox, string, string, Task<string?>> rule)
    {
        ArgumentNullException.ThrowIfNull(place);
        ArgumentNullException.ThrowIfNull(limits);
        try
        {
            await using var sandbox = await sandboxes.OpenAsync(new ResolvedProject { Name = $"poc-target-{place.Target}" }, ct);
            var (defaultHead, sha, notOurs) = await checkout.OpenAsync(sandbox, place, commit, ct);
            if (sha is null) return PocBranchRead.Refused(new(PocArchiveChecks.Paths, notOurs!));
            if (await rule(sandbox, sha, defaultHead) is { } outside) return PocBranchRead.Refused(new(PocArchiveChecks.Paths, outside));
            if (await tree.ShapeRefusalAsync(sandbox, place, sha, limits, ct) is { } shape) return PocBranchRead.Refused(shape) with { CommitSha = sha };
            await checkout.CheckOutAsync(sandbox, place, sha, ct);
            var entries = await tree.ListAsync(sandbox, place, sha, ct);
            if (tree.RefusalOf(entries, limits) is { } bounds) return PocBranchRead.Refused(bounds) with { CommitSha = sha };
            return new PocBranchRead(await bytes.ReadAsync(sandbox, place.Folder, entries, ct), sha, null, null);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            return PocBranchRead.Failed($"the PoC's folder could not be read from {place.Repo.Name}:{place.Branch}: {e.Message}");
        }
    }
}
