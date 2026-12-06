namespace AgentSmith.Server.Models.ConfigOverview;

/// <summary>
/// 2026-12-06-6e96a: one configured agent's model places held now, counted on its deployment — agents sharing a
/// deployment show the same count — and the limit the configuration states for it; null is no limit.
/// </summary>
public sealed record AgentRunsInUseView(string Agent, int InUse, int? Limit);
