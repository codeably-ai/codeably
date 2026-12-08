namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933db: what a poc-deploy run's intake reads about the revision it was seeded with — the PoC's
/// state and folder, the revision's state, and where its archive is stored.</summary>
public sealed record PocIntakeSubject(
    long PocId, string PocName, string PocState, int Revision, string RevisionState, string UploadSession, string UploadId)
{
    /// <summary>2026-12-07-77d3c: PocRevisionSources — branch: the files are the PoC's folder on its branch.</summary>
    public string? Source { get; init; }

    public bool IsBranch => PocRevisionSources.IsBranch(Source);

    /// <summary>2026-12-07-77d3c: the commit a branch revision names; null for the branch head, which the intake resolves.</summary>
    public string? CommitSha { get; init; }

    public string Target { get; init; } = string.Empty;

    public string Folder { get; init; } = string.Empty;

    public string Branch { get; init; } = string.Empty;

    /// <summary>2026-12-07-77d3c: the commit of the revision the PoC runs, the base a branch revision is compared with;
    /// null when none runs (the branch's base on the default branch is the base then).</summary>
    public string? PublishedCommitSha { get; init; }
}
