using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>
/// 2026-12-20-7534d: the connector of type mail on the data layer's seam — over Microsoft Graph with the person's own token
/// (Mail.Read.Shared). A folder of the slice is a table: a query lists its messages (the form), one with <c>id =</c> reads
/// that message with its text body and is refused unless the message's parentFolderId is the folder's. The form needs no source.
/// </summary>
public sealed class GraphMailConnector(GraphMailClient graph, GraphMailFilter filters, GraphMailRows rows) : IDataConnector
{
    private static readonly HashSet<string> WellKnown = new(StringComparer.OrdinalIgnoreCase)
    {
        "inbox", "sentitems", "drafts", "deleteditems", "archive", "junkemail", "outbox",
    };

    public string Type => ConnectionTypes.Mail;

    public Task<IReadOnlyList<DataTable>> SchemaAsync(McpServerEntity connection, int timeoutSeconds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<DataTable>>(
            [.. MailForm.SliceOf(connection?.Folders).Select(t => new DataTable(t.Name, [.. t.Columns.Select(c => new DataColumn(c))]))]);

    public async Task<DataRows> QueryAsync(McpServerEntity connection, CheckedDataQuery query, DataSourceCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(query);
        var folderId = await FolderIdAsync(connection, query.Table.Name, call, ct);
        var id = query.Filters.FirstOrDefault(f => string.Equals(f.Column, MailForm.Id, StringComparison.OrdinalIgnoreCase));
        return id is null ? await ListAsync(connection, folderId, query, call, ct) : await ReadAsync(connection, folderId, id, query, call, ct);
    }

    private async Task<DataRows> ListAsync(McpServerEntity connection, string folderId, CheckedDataQuery query, DataSourceCall call, CancellationToken ct)
    {
        var (filter, search) = filters.Of(query);
        var path = $"/mailFolders/{Uri.EscapeDataString(folderId)}/messages?$select={GraphMailRows.Select}&$top={query.Limit}"
            + (filter is null ? string.Empty : $"&$filter={Uri.EscapeDataString(filter)}")
            + (search is null ? (query.Offset > 0 ? $"&$skip={query.Offset}" : string.Empty) : $"&$search={Uri.EscapeDataString(search)}");
        var page = await graph.GetAsync(connection.Mailbox, path, call, connection.Id, ct)
            ?? throw new DataSourceException($"Connection '{connection.Id}': folder '{query.Table.Name}' answered no messages.");
        var messages = page.TryGetProperty("value", out var value) ? value.EnumerateArray().ToList() : [];
        return new DataRows(query.Columns, [.. messages.Select(m => rows.Row(m, query.Columns))], page.TryGetProperty("@odata.nextLink", out _));
    }

    private async Task<DataRows> ReadAsync(
        McpServerEntity connection, string folderId, DataFilter id, CheckedDataQuery query, DataSourceCall call, CancellationToken ct)
    {
        var messageId = id.Op == "=" && id.Value is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;
        if (string.IsNullOrWhiteSpace(messageId)) throw new DataRefusedException(DataRefusalKind.Invalid, "A message is read with id = the message's id (a text).");
        var message = await graph.GetAsync(connection.Mailbox, $"/messages/{Uri.EscapeDataString(messageId)}?$select={GraphMailRows.Select},body,parentFolderId", call, connection.Id, ct);
        var parent = message is { } m && m.TryGetProperty("parentFolderId", out var p) ? p.GetString() : null;
        if (message is null || !string.Equals(parent, folderId, StringComparison.Ordinal))
            throw new DataRefusedException(DataRefusalKind.Forbidden,
                $"Message '{messageId}' is not in folder '{query.Table.Name}' of connection '{connection.Id}' (mcp_servers.{connection.Id}.folders); a message is read only from a folder of the slice.");
        IReadOnlyList<string> columns = [.. query.Columns, MailForm.Body];
        return new DataRows(columns, [rows.Row(message.Value, columns)], false);
    }

    private async Task<string> FolderIdAsync(McpServerEntity connection, string folder, DataSourceCall call, CancellationToken ct)
    {
        var path = WellKnown.Contains(folder)
            ? $"/mailFolders/{Uri.EscapeDataString(folder.ToLowerInvariant())}?$select=id"
            : $"/mailFolders?$select=id&$filter={Uri.EscapeDataString($"displayName eq {GraphMailFilter.Literal(folder)}")}";
        var answer = await graph.GetAsync(connection.Mailbox, path, call, connection.Id, ct);
        var found = answer is not { } a ? null
            : a.TryGetProperty("value", out var list) ? list.EnumerateArray().Select(f => f.GetProperty("id").GetString()).FirstOrDefault()
            : a.TryGetProperty("id", out var single) ? single.GetString() : null;
        return found ?? throw new DataRefusedException(DataRefusalKind.Invalid,
            $"Folder '{folder}' of connection '{connection.Id}' (mcp_servers.{connection.Id}.folders) is not in the mailbox it reads.");
    }
}
