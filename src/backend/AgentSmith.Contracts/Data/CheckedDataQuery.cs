using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534c: a <see cref="DataQuery"/> the data layer passed — its table's slice entry, the columns to read, the
/// filters and orderings, the row limit decided for the caller and the offset. A connector takes every identifier from
/// <see cref="Table"/>, never from the query's own spelling. 2026-12-20-7534d: a mail connection's search text.
/// </summary>
public sealed record CheckedDataQuery(
    ConnectionSliceTable Table,
    IReadOnlyList<string> Columns,
    IReadOnlyList<DataFilter> Filters,
    IReadOnlyList<DataOrder> OrderBy,
    int Limit,
    int Offset,
    string? Search = null);
