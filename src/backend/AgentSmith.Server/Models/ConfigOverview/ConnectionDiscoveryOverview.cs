namespace AgentSmith.Server.Models.ConfigOverview;

/// <summary>
/// 2026-12-06-6e96a: one catalog connection's recorded discovery — the repos its last success found, when, and the last
/// attempt with its error. All null when nothing was ever recorded.
/// </summary>
public sealed record ConnectionDiscoveryOverview(
    string Connection, int? ReposFound, DateTimeOffset? DiscoveredAt, DateTimeOffset? LastAttemptAt, string? LastError);
