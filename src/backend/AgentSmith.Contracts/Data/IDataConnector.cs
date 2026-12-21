using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Contracts.Data;

/// <summary>
/// 2026-12-20-7534c: what reads one connection type — registered by <see cref="Type"/>. <see cref="SchemaAsync"/> lists
/// the source's tables and columns for the connection form; <see cref="QueryAsync"/> runs a checked query read-only,
/// its identifiers taken from the slice entry and its values bound. 2026-12-20-7534d: under a <see cref="DataSourceCall"/>,
/// which carries a delegated connection's access token; a refusal by a rule of the type is a <see cref="DataRefusedException"/>.
/// </summary>
public interface IDataConnector
{
    string Type { get; }

    Task<IReadOnlyList<DataTable>> SchemaAsync(McpServerEntity connection, int timeoutSeconds, CancellationToken ct);

    Task<DataRows> QueryAsync(McpServerEntity connection, CheckedDataQuery query, DataSourceCall call, CancellationToken ct);
}
