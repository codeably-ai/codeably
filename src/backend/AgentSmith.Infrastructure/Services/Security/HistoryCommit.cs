namespace AgentSmith.Infrastructure.Services.Security;

/// <summary>2026-12-10-0e50d: one commit of the history walk — its sha, commit date and the per-file patches.</summary>
public sealed record HistoryCommit(string Sha, DateTimeOffset? CommittedAt, IReadOnlyList<(string File, string Patch)> Changes);
