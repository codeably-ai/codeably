namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: one ordering of a <see cref="DataQuery"/> — a slice column, ascending unless descending.</summary>
public sealed record DataOrder(string Column, bool Descending = false);
