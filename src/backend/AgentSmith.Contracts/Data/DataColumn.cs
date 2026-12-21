namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: one column of a described table; <see cref="Masked"/> when an agent sees it as "***".</summary>
public sealed record DataColumn(string Name, bool Masked = false);
