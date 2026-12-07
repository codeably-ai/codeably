namespace AgentSmith.Application.Services.Memory;

/// <summary>2026-12-07-023db: one store's answer to a recall — its matches, or why it could not be read.</summary>
public sealed record MemorySourceRead(string Label, IReadOnlyList<MemoryRecallMatch> Matches, string? Failure = null);
