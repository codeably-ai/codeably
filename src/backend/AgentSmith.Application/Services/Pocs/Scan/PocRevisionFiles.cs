using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Scan;

/// <summary>2026-11-23-933dc: a validated revision's files from its stored upload, checked against its manifest — what
/// the scan reads and the commit writes. A purged upload, a missing manifest or a mismatch is a failure naming why.
/// 2026-12-07-77d3c: the one reader for both sources — a branch revision's files come from git at its commit
/// (<see cref="PocBranchFiles"/>), checked against the same manifest; <see cref="ArchiveAsync"/> gives the intake either
/// source as the archive it checks.</summary>
public sealed class PocRevisionFiles(
    IPocIntakeStore uploads, PocManifestFiles manifests, IPocBranchFiles branch, PocFilesZip zip, PocArchiveLimitsSource limits)
{
    public async Task<(IReadOnlyList<ReferenceSetFile> Files, string? Failure)> ReadAsync(PocScanSubject subject, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        if (subject.ManifestJson is not { } manifest)
            return ([], $"revision {subject.Revision} of '{subject.PocName}' has no validated manifest");
        if (subject.IsBranch) return await ReadBranchAsync(subject, manifest, ct);
        if (await uploads.ArchiveAsync(subject.UploadSession, subject.UploadId, ct) is not { } archive)
            return ([], $"the upload of revision {subject.Revision} of '{subject.PocName}' is gone; import the ZIP again");
        return manifests.Read(archive, manifest);
    }

    /// <summary>2026-12-07-77d3c: the archive the intake checks — the stored upload, or the branch commit's files as a ZIP.</summary>
    public async Task<PocRevisionArchive> ArchiveAsync(PocIntakeSubject subject, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(subject);
        if (!subject.IsBranch)
            return await uploads.ArchiveAsync(subject.UploadSession, subject.UploadId, ct) is { } archive
                ? new(archive, null, null, null)
                : new(null, null, null, $"The upload of revision {subject.Revision} of '{subject.PocName}' is gone; upload the ZIP again.");
        var read = await branch.AdmitAsync(
            new PocBranchRevision(subject.Target, subject.Branch, subject.Folder, subject.CommitSha, subject.PublishedCommitSha), limits.Current(), ct);
        if (read.Failure is { } failure) return new(null, null, null, $"Revision {subject.Revision} of '{subject.PocName}' was not read: {failure}.");
        return read.Refusal is { } refusal ? new(null, read.CommitSha, refusal, null) : new(zip.Build(read.Files), read.CommitSha, null, null);
    }

    private async Task<(IReadOnlyList<ReferenceSetFile>, string?)> ReadBranchAsync(PocScanSubject subject, string manifest, CancellationToken ct)
    {
        if (subject.CommitSha is not { } sha) return ([], $"revision {subject.Revision} of '{subject.PocName}' names no commit");
        var read = await branch.ReadAsync(new PocBranchRevision(subject.Target, subject.Branch, subject.Folder, sha, null), limits.Current(), ct);
        if ((read.Failure ?? read.Refusal?.Reason) is { } unread) return ([], unread);
        return manifests.Match(read.Files, manifest);
    }
}
