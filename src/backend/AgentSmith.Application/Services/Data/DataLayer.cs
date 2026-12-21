using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-20-7534c: the one enforcement point for every data read — the connection from the catalog as it stands, then
/// in order: assigned, mode, approved (<see cref="DataAccessRule"/>); a connector for its type; the query against the
/// slice and the caller's row limit (<see cref="DataQueryCheck"/>); the read through the connector, read-only, under
/// data_layer.query_timeout_seconds; masked values for an agent (<see cref="DataRowMask"/>). 2026-12-20-7534f: every call,
/// answered or refused, is recorded in the access log before its answer leaves (<see cref="DataAccessRecorder"/>).
/// 2026-12-20-7534d: a delegated connection reads with the person's own access token (<see cref="IDelegatedTokens"/>), and
/// its log entry names the mailbox, the folder and the message.
/// </summary>
public sealed class DataLayer(
    IConfigStore store, DataAccessRule access, DataQueryCheck check, DataRowMask mask, DataLayerConfigSource config,
    IEnumerable<IDataConnector> connectors, DataAccessRecorder recorder, IDelegatedTokens tokens) : IDataLayer
{
    public async Task<DataAnswer<IReadOnlyList<DataTable>>> DescribeAsync(string connection, DataCaller caller, CancellationToken ct)
    {
        var attempt = recorder.Begin(connection, caller, DataAccessWords.Describe, null);
        return await recorder.SealAsync(attempt, await DescribeOpenAsync(connection, caller, ct), null, ct);
    }

    public async Task<DataAnswer<DataRows>> QueryAsync(string connection, DataQuery query, DataCaller caller, CancellationToken ct)
    {
        var attempt = recorder.Begin(connection, caller, DataAccessWords.Query, Sent(Find(connection), query));
        var answer = await QueryOpenAsync(connection, query, caller, ct);
        return await recorder.SealAsync(attempt, answer, answer.Value?.Rows.Count, ct);
    }

    private async Task<DataAnswer<IReadOnlyList<DataTable>>> DescribeOpenAsync(string connection, DataCaller caller, CancellationToken ct)
    {
        var (entity, _, refusal) = await OpenAsync(connection, caller, DataAccessWords.Describe, ct);
        return refusal is not null ? DataAnswer<IReadOnlyList<DataTable>>.Refused(refusal.Value.Kind, refusal.Value.Reason)
            : new DataAnswer<IReadOnlyList<DataTable>>(mask.Describe(entity!));
    }

    private async Task<DataAnswer<DataRows>> QueryOpenAsync(string connection, DataQuery query, DataCaller caller, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (entity, connector, refusal) = await OpenAsync(connection, caller, DataAccessWords.Query, ct);
        if (refusal is not null) return DataAnswer<DataRows>.Refused(refusal.Value.Kind, refusal.Value.Reason);
        var settings = config.Current();
        var (checkedQuery, invalid) = check.Check(entity!, query, caller, settings);
        if (checkedQuery is null) return DataAnswer<DataRows>.Refused(DataRefusalKind.Invalid, invalid!);
        var (call, unsigned) = await CallAsync(entity!, caller, settings.QueryTimeoutSeconds, ct);
        if (call is null) return DataAnswer<DataRows>.Refused(DataRefusalKind.Forbidden, unsigned!);
        try
        {
            var rows = await connector!.QueryAsync(entity!, checkedQuery, call, ct);
            return new DataAnswer<DataRows>(mask.ForCaller(rows, checkedQuery.Table, caller));
        }
        catch (DataRefusedException ex)
        {
            return DataAnswer<DataRows>.Refused(ex.Kind, ex.Message);
        }
        catch (DataSourceException ex)
        {
            return DataAnswer<DataRows>.Refused(DataRefusalKind.Failed, ex.Message);
        }
    }

    // 2026-12-20-7534d: a delegated connection reads as the person — the rule admitted an app caller only.
    private async Task<(DataSourceCall?, string?)> CallAsync(McpServerEntity entity, DataCaller caller, int timeoutSeconds, CancellationToken ct)
    {
        if (entity.Mode != ConnectionModes.Delegated) return (new DataSourceCall(timeoutSeconds), null);
        var token = await tokens.AccessForAsync(caller.Principal ?? string.Empty, entity, ct);
        return token.Token is { } held ? (new DataSourceCall(timeoutSeconds, held), null) : (null, token.Refusal);
    }

    private async Task<(McpServerEntity?, IDataConnector?, (DataRefusalKind Kind, string Reason)?)> OpenAsync(
        string name, DataCaller caller, string action, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var entity = Find(name);
        if (entity is null) return (null, null, (DataRefusalKind.Forbidden, $"Connection '{name}' is not in the catalog (mcp_servers)."));
        if (await access.RefusalAsync(entity, caller, action, ct) is { } refused) return (entity, null, (DataRefusalKind.Forbidden, refused));
        var connector = connectors.FirstOrDefault(c => c.Type == entity.Type);
        return connector is null
            ? (entity, null, (DataRefusalKind.Invalid, $"Connection '{entity.Id}' is of type '{entity.Type}' (mcp_servers.{entity.Id}.type), which the data layer does not read."))
            : (entity, connector, null);
    }

    // 2026-12-20-7534d: the log keeps a mail read's mailbox (own: the person's), folder and message id with the query.
    private static object Sent(McpServerEntity? connection, DataQuery query)
    {
        if (connection?.Type != ConnectionTypes.Mail || query is null) return query!;
        var message = query.Filters?.FirstOrDefault(f => string.Equals(f.Column, MailForm.Id, StringComparison.OrdinalIgnoreCase))?.Value?.ToString();
        var mailbox = string.IsNullOrWhiteSpace(connection.Mailbox) ? "own" : connection.Mailbox;
        return new { mailbox, folder = query.Table, messageId = message, query };
    }

    private McpServerEntity? Find(string? name) => store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, name?.Trim()));
}
