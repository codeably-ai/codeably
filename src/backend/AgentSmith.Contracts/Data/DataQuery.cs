namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534c: a structured read of one table of a connection's slice — never SQL, so the slice is enforced on names.
/// No columns reads every slice column of the table; no limit reads as many rows as the caller may ask for.
/// 2026-12-20-7534d: <see cref="Search"/> is a full-text search, which only a mail connection offers.
/// </summary>
public sealed record DataQuery(
    string Table,
    IReadOnlyList<string>? Columns = null,
    IReadOnlyList<DataFilter>? Filters = null,
    IReadOnlyList<DataOrder>? OrderBy = null,
    int? Limit = null,
    int? Offset = null,
    string? Search = null);
