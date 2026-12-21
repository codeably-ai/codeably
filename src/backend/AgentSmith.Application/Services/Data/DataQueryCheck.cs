using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-20-7534c: a query held against its connection's slice — table, columns, filter columns and order columns all in
/// the slice; operators of the closed list; no agent filter or order on a masked column (its value would leak through the
/// rows a condition selects); the row limit per call, an agent's at most the connection's agent_row_limit (else
/// data_layer's), an app's at most data_layer.app_max_rows. Each refusal names the rule, the value and the key.
/// </summary>
public sealed class DataQueryCheck
{
    public (CheckedDataQuery? Query, string? Refusal) Check(McpServerEntity connection, DataQuery query, DataCaller caller, DataLayerConfig config)
    {
        var slice = connection.Slice ?? [];
        var table = slice.FirstOrDefault(t => ConfigNames.AreSame(t.Name, query.Table?.Trim()));
        if (table is null)
            return (null, $"Table '{query.Table}' is not in the slice of connection '{connection.Id}' (mcp_servers.{connection.Id}.slice); it holds {Names(slice.Select(t => t.Name))}.");
        var columns = query.Columns is { Count: > 0 } asked ? asked : table.Columns;
        var filters = query.Filters ?? [];
        var orders = query.OrderBy ?? [];
        var named = columns.Concat(filters.Select(f => f.Column)).Concat(orders.Select(o => o.Column));
        if (named.FirstOrDefault(c => table.Column(c) is null) is { } stray)
            return (null, $"Column '{stray}' is not in the slice of table '{table.Name}' (mcp_servers.{connection.Id}.slice); it holds {Names(table.Columns)}.");
        if (filters.FirstOrDefault(f => !DataFilterOps.IsKnown(f.Op)) is { } op)
            return (null, $"Operator '{op.Op}' is not one of {string.Join(" ", DataFilterOps.All)}.");
        if (!string.IsNullOrWhiteSpace(query.Search) && connection.Type != ConnectionTypes.Mail) // 2026-12-20-7534d
            return (null, $"Connection '{connection.Id}' is of type '{connection.Type}'; a search text is offered by mail connections only. Use filters.");
        if (caller.IsAgent && filters.Select(f => f.Column).Concat(orders.Select(o => o.Column)).FirstOrDefault(table.IsMasked) is { } masked)
            return (null, $"Column '{table.Name}.{masked}' is masked (mcp_servers.{connection.Id}.slice masked); an agent may not filter or order on it.");
        return Limited(connection, query, caller, config, table, [.. columns.Select(c => table.Column(c)!)], filters, orders);
    }

    private static (CheckedDataQuery?, string?) Limited(McpServerEntity connection, DataQuery query, DataCaller caller, DataLayerConfig config,
        ConnectionSliceTable table, IReadOnlyList<string> columns, IReadOnlyList<DataFilter> filters, IReadOnlyList<DataOrder> orders)
    {
        var (max, key, reason) = caller.IsAgent
            ? (connection.AgentRowLimit ?? config.AgentRowLimit,
                connection.AgentRowLimit is null ? $"{DataLayerConfig.Key}.agent_row_limit" : $"mcp_servers.{connection.Id}.agent_row_limit",
                "it bounds one answer's size in the model context")
            : (config.AppMaxRows, $"{DataLayerConfig.Key}.app_max_rows", "it bounds the memory one app response takes");
        var limit = query.Limit ?? max;
        if (limit < 1) return (null, $"A limit of {limit} asks for no rows; ask for 1 to {max}.");
        if (limit > max) return (null, $"A limit of {limit} is over {max} ({key}) per call: {reason}. Ask for fewer rows and page with offset.");
        if (query.Offset is < 0) return (null, $"An offset of {query.Offset} is before the first row.");
        return (new CheckedDataQuery(table, columns, filters, orders, limit, query.Offset ?? 0, query.Search?.Trim()), null);
    }

    private static string Names(IEnumerable<string> names) => string.Join(", ", names) is { Length: > 0 } list ? list : "nothing";
}
