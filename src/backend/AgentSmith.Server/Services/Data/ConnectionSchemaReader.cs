using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Server.Services.Data;

/// <summary>2026-12-20-7534c: the tables and columns a connection's source holds, for the form an admin ticks the slice in
/// — read through the connector of its type under data_layer.query_timeout_seconds. Not the data layer: no rows are read,
/// and only connections.write reaches it.</summary>
internal sealed class ConnectionSchemaReader(IConfigStore store, IEnumerable<IDataConnector> connectors, DataLayerConfigSource config)
{
    public async Task<IResult> ReadAsync(string id, CancellationToken ct)
    {
        if (store.GetMcpServers().FirstOrDefault(c => ConfigNames.AreSame(c.Id, id)) is not { } connection) return Results.NotFound();
        if (connectors.FirstOrDefault(c => c.Type == connection.Type) is not { } connector)
            return Results.Text($"Connection '{connection.Id}' is of type '{connection.Type}', whose schema the data layer does not read.", "text/plain", statusCode: StatusCodes.Status400BadRequest);
        try
        {
            return Results.Ok(new { tables = await connector.SchemaAsync(connection, config.Current().QueryTimeoutSeconds, ct) });
        }
        catch (DataSourceException ex)
        {
            return Results.Text(ex.Message, "text/plain", statusCode: StatusCodes.Status502BadGateway);
        }
    }
}
