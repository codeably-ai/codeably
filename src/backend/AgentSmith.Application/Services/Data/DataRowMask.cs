using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534c: the rows an agent receives — every value of a masked column replaced by "***", so the model
/// never sees it. An app's rows, which go to a signed-in person and no model, are returned as read.</summary>
public sealed class DataRowMask
{
    public const string Masked = "***";

    public DataRows ForCaller(DataRows rows, ConnectionSliceTable table, DataCaller caller)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (!caller.IsAgent) return rows;
        var masked = rows.Columns.Select(table.IsMasked).ToList();
        if (!masked.Contains(true)) return rows;
        return rows with
        {
            Rows = [.. rows.Rows.Select(row => (IReadOnlyList<object?>)[.. row.Select((value, i) => masked[i] && value is not null ? Masked : value)])],
        };
    }

    public IReadOnlyList<DataTable> Describe(McpServerEntity connection) =>
        [.. (connection.Slice ?? []).Select(t => new DataTable(t.Name, [.. t.Columns.Select(c => new DataColumn(c, t.IsMasked(c)))]))];
}
