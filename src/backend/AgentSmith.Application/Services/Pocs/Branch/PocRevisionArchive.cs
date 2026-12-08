namespace AgentSmith.Application.Services.Pocs.Branch;

/// <summary>2026-12-07-77d3c: what the intake checks — the archive (a stored upload, or a branch commit's files as a ZIP)
/// and, for a branch revision, the commit it resolved to; or the rule that refused the commit before it became an archive,
/// or why it could not be read.</summary>
public sealed record PocRevisionArchive(byte[]? Zip, string? CommitSha, PocRuleRefusal? Refusal, string? Failure);
