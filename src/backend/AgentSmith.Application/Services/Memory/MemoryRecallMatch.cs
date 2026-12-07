using AgentSmith.Contracts.Memory;

namespace AgentSmith.Application.Services.Memory;

/// <summary>2026-12-07-023db: one memory recall found — where it came from, its standing, and its project record
/// when the project's own store holds it.</summary>
public sealed record MemoryRecallMatch(
    string Repository, MemoryEntry Entry, MemoryStanding Standing, ProjectMemoryRecord? Kept);
