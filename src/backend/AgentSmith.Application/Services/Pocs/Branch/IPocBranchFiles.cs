using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: a branch revision's files from git — see <see cref="PocBranchFiles"/>.</summary>
public interface IPocBranchFiles
{
    /// <summary>The intake's read: the commit resolved (the head when none is named), held to the folder-only rule and an
    /// upload's bounds, then read.</summary>
    Task<PocBranchRead> AdmitAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct);

    /// <summary>The scan's read of the commit the intake admitted (<see cref="PocBranchRevision.CommitSha"/>).</summary>
    Task<PocBranchRead> ReadAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct);

    /// <summary>2026-12-07-77d3e: the folder at the branch head, held to an upload's bounds and no folder-only rule — what a
    /// preview wake reads its template version from.</summary>
    Task<PocBranchRead> HeadAsync(PocBranchRevision revision, PocArchiveLimits limits, CancellationToken ct);
}
