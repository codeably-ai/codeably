using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Data;

/// <summary>
/// 2026-12-20-7534c: the one enforcement point for every data read — the connection from the catalog as it stands, then
/// in order: assigned, technical, approved (<see cref="DataAccessRule"/>); a connector for its type; the query against the
/// slice and the caller's row limit (<see cref="DataQueryCheck"/>); the read through the connector, read-only, under
/// data_layer.query_timeout_seconds; masked values for an agent (<see cref="DataRowMask"/>). 2026-12-20-7534f: every call,
/// answered or refused, is recorded in the access log before its answer leaves (<see cref="DataAccessRecorder"/>).
/// </summary>
public sealed class DataLayer(
    IConfigStore store, DataAccessRule access, DataQueryCheck check, DataRowMask mask, DataLayerConfigSource config,
    IEnumerable<IDataConnector> connectors, DataAccessRecorder recorder) : IDataLayer
{
    public async Task<DataAnswer<IReadOnlyList<DataTable>>> DescribeAsync(string connection, DataCaller caller, CancellationToken ct)
    {
        var attempt = recorder.Begin(connection, caller, DataAccessWords.Describe, null);
        return await recorder.SealAsync(attempt, await DescribeOpenAsync(connection, caller, ct), null, ct);
    }

    public async Task<DataAnswer<DataRows>> QueryAsync(string connection, DataQuery query, DataCaller caller, CancellationToken ct)
    {
        var attempt = recorder.Begin(connection, caller, DataAccessWords.Query, query);
        var answer = await QueryOpenAsync(connection, query, caller, ct);
        return await recorder.SealAsync(attempt, answer, answer.Value?.Rows.Count, ct);
    }

    private async Task<DataAnswer<IReadOnlyList<DataTable>>> DescribeOpenAsync(string connection, DataCaller caller, CancellationToken ct)
    {
        var (entity, _, refusal) = await OpenAsync(connection, caller, ct);
        return refusal is not null ? DataAnswer<IReadOnlyList<DataTable>>.Refused(refusal.Value.Kind, refusal.Value.Reason)
            : new DataAnswer<IReadOnlyList<DataTable>>(mask.Describe(entity!));
    }

    private async Task<DataAnswer<DataRows>> QueryOpenAsync(string connection, DataQuery query, DataCaller caller, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var (entity, connector, refusal) = await OpenAsync(connection, caller, ct);
        if (refusal is not null) return DataAnswer<DataRows>.Refused(refusal.Value.Kind, refusal.Value.Reason);
        var settings = config.Current();
        var (checkedQuery, invalid) = check.Check(entity!, query, caller, settings);
        if (checkedQuery is null) return DataAnswer<DataRows>.Refused(DataRefusalKind.Invalid, invalid!);
        try
        {
            var rows = await connector!.QueryAsync(entity!, checkedQuery, settings.QueryTimeoutSeconds, ct);
            return new DataAnswer<DataRows>(mask.ForCaller(rows, checkedQuery.Table, caller));
        }
        catch (DataSourceException ex)
        {
            return DataAnswer<DataRows>.Refused(DataRefusalKind.Failed, ex.Message);
        }
    }

    private async Task<(McpServerEntity?, IDataConnector?, (DataRefusalKind Kind, string Reason)?)> OpenAsync(
        string name, DataCaller caller, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var entity = store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, name?.Trim()));
        if (entity is null) return (null, null, (DataRefusalKind.Forbidden, $"Connection '{name}' is not in the catalog (mcp_servers)."));
        if (await access.RefusalAsync(entity, caller, ct) is { } refused) return (entity, null, (DataRefusalKind.Forbidden, refused));
        var connector = connectors.FirstOrDefault(c => c.Type == entity.Type);
        return connector is null
            ? (entity, null, (DataRefusalKind.Invalid, $"Connection '{entity.Id}' is of type '{entity.Type}' (mcp_servers.{entity.Id}.type), which the data layer does not read."))
            : (entity, connector, null);
    }
}
