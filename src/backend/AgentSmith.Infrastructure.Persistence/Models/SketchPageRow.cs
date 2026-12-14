namespace AgentSmith.Infrastructure.Persistence.Models;

/// <summary>2026-12-14-666cb: one stored sketch version's page, without its bytes — its conversation, its set, its key
/// (spec id or screen name), its row id (the version is its rank among the key's rows) and whether a screenshot is held.</summary>
public sealed record SketchPageRow(string SessionId, string SetId, string Key, long Id, DateTimeOffset At, bool HasShot);
