using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: a branch revision's files as read from git — the folder's files (paths relative to it) at
/// <see cref="CommitSha"/>; or the rule that refuses the commit, as a ZIP would be refused; or why git could not be read.</summary>
public sealed record PocBranchRead(IReadOnlyList<ReferenceSetFile> Files, string? CommitSha, PocRuleRefusal? Refusal, string? Failure)
{
    public static PocBranchRead Refused(PocRuleRefusal refusal) => new([], null, refusal, null);

    public static PocBranchRead Failed(string failure) => new([], null, null, failure);
}
