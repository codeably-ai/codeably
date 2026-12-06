namespace AgentSmith.Server.Models.ConfigOverview;

/// <summary>
/// 2026-12-06-6e96a: one PoC the caller sees — its shown state, its running revision's rollout, its lifetime, and its
/// latest revision's scan (null when it has no revision): blocked at a stage, and the blocking findings no overrule lifted.
/// </summary>
public sealed record PocOverviewView(
    long Id, string Name, string Target, string? Project, string State, string? Rollout, int? DaysLeft, bool Expired,
    bool? ScanBlocked, int? ScanBlocks);
