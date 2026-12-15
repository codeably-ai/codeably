namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-14-666cf: one launch of a run — when it began and ended, and how (RunSegment).</summary>
public sealed record DeliverySegmentRow(string RunId, DateTimeOffset StartedAt, DateTimeOffset? EndedAt, string? EndStatus);
