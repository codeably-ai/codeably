namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: the branch revision to read — the PoC's target, branch and folder, the commit it names (null:
/// the branch head) and the commit the PoC runs (the base of the folder-only rule; null before its first publish).
/// 2026-12-20-7534j: and the repository to read it from — a project's, for a ticket branch preview; null: the target's
/// source repo.</summary>
public sealed record PocBranchRevision(
    string Target, string Branch, string Folder, string? CommitSha, string? PublishedCommitSha,
    AgentSmith.Contracts.Models.Configuration.RepoConnection? Repo = null);
