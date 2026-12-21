namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-11-23-c81eb: what the GitOps commit reads and writes on a PoC. <see cref="RecordDeployedAsync"/> is the one
/// writer of the row's desired state and seal fingerprint, called only after the commit landed or the branch was found
/// already holding the render; <see cref="ClearSealFingerprintAsync"/> makes the next run seal again when a sealed file
/// the PoC needs is missing on the branch.
/// </summary>
public interface IPocGitOpsStore
{
    Task<PocGitOpsSubject?> ReadAsync(long pocId, CancellationToken ct);

    Task<PocRenderRevision?> RevisionAsync(long pocId, int revision, CancellationToken ct);

    Task RecordDeployedAsync(long pocId, PocDesiredState desired, string? sealFingerprint, CancellationToken ct);

    Task ClearSealFingerprintAsync(long pocId, CancellationToken ct);

    /// <summary>2026-11-23-c81ed: after a delete commit landed (or the branch held no folder any more) — Revision,
    /// ImageDigest and the seal fingerprint null, so git and the row agree while the follow is pending or failed.</summary>
    Task RecordAbsentAsync(long pocId, CancellationToken ct);

    /// <summary>2026-12-21-0b32: the PoC's Pocs.GuardState (PocGuardStates) — set by the GitOps commit and the live check.</summary>
    Task RecordGuardStateAsync(long pocId, string state, CancellationToken ct);

    /// <summary>2026-12-21-0b32: the key of one PoC of <paramref name="target"/> rendered behind its guard (rendered or
    /// verified), for Check template's network probe; null when there is none.</summary>
    Task<string?> GuardedPocAsync(string target, CancellationToken ct);
}
