namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: one table as the data layer describes it — of the slice for a caller, of the source for the
/// connection form.</summary>
public sealed record DataTable(string Name, IReadOnlyList<DataColumn> Columns);
