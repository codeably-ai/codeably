using System.ComponentModel;
using System.Text.Json;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Data;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// 2026-12-20-7534c: data_read — an agent reads a database connection through the data layer, which holds the connection
/// string and enforces the slice, the masked columns and the row limit; the model sees only what the layer answers, masked
/// values as "***". Describe lists the slice; query reads one table with structured filters, never SQL. A refusal is
/// passed on as the layer words it, naming the rule, the value and the key.
/// </summary>
public sealed class DataReadToolHost(IDataLayer layer, IReadOnlyList<string> connections, DataCaller caller) : IToolHost
{
    public const string Name = "data_read";

    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? phase, string? investigatorMode) =>
        [AIFunctionFactory.Create(DataRead, name: Name)];

    [Description("Reads a database connection this work was given, read-only. action 'describe' lists its tables and columns (masked columns marked: you see their values as ***, and may not filter or order on them). action 'query' reads one table: name the table, optionally the columns, filters (column, op one of = <> < <= > >= in like is_null, value), order_by and limit/offset — no SQL. A limit over the connection's row limit is refused; page with offset. A mail connection answers describe only: its folders and the form of a message, never mail. Use what you read to build and to reason; do not paste rows into the conversation.")]
    public async Task<string> DataRead(
        [Description("The connection's name.")] string connection,
        [Description("'describe' or 'query'.")] string action,
        [Description("query: the table, as describe names it.")] string? table = null,
        [Description("query: the columns to read; none reads every column of the table.")] string[]? columns = null,
        [Description("query: the conditions, all of which must hold.")] DataFilter[]? filters = null,
        [Description("query: the orderings.")] DataOrder[]? order_by = null,
        [Description("query: the most rows to return.")] int? limit = null,
        [Description("query: the rows to skip first.")] int? offset = null,
        CancellationToken ct = default)
    {
        if (!connections.Contains(connection?.Trim() ?? string.Empty, StringComparer.OrdinalIgnoreCase))
            return $"Error: '{connection}' is not a connection this work was given; it has {string.Join(", ", connections)}.";
        if (string.Equals(action, "describe", StringComparison.OrdinalIgnoreCase))
            return Described(await layer.DescribeAsync(connection!, caller, ct));
        if (!string.Equals(action, "query", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(table))
            return "Error: action is 'describe', or 'query' with a table.";
        var query = new DataQuery(table, columns, filters, order_by, limit, offset);
        return Rows(await layer.QueryAsync(connection!, query, caller, ct), query);
    }

    private static string Described(DataAnswer<IReadOnlyList<DataTable>> answer) => answer.Value is not { } tables
        ? $"{Name} refused: {answer.Refusal}"
        : string.Join("\n", tables.Select(t => $"{t.Name}: {string.Join(", ", t.Columns.Select(c => c.Masked ? c.Name + " (masked)" : c.Name))}"));

    private static string Rows(DataAnswer<DataRows> answer, DataQuery query)
    {
        if (answer.Value is not { } rows) return $"{Name} refused: {answer.Refusal}";
        var more = rows.HasMore ? $"\nMore rows exist: ask again with offset {(query.Offset ?? 0) + rows.Rows.Count}." : string.Empty;
        return JsonSerializer.Serialize(new { columns = rows.Columns, rows = rows.Rows }) + more;
    }
}
