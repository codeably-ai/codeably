using System.Data.Common;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Persistence.Services.Data;

/// <summary>
/// 2026-12-20-7534c: the connector of type database — picks the dialect by the connection's provider, resolves the
/// connection string from the secret it names at the moment of use, compiles the checked query and reads it. A failure of
/// the source is a <see cref="DataSourceException"/> naming the connection and the kind of failure, never the string.
/// </summary>
public sealed class DatabaseDataConnector(
    IEnumerable<IDataSqlDialect> dialects, DataSqlCompiler compiler, DataSqlReader reader, ISecretValues secrets,
    ILogger<DatabaseDataConnector> logger) : IDataConnector
{
    public string Type => ConnectionTypes.Database;

    public Task<IReadOnlyList<DataTable>> SchemaAsync(McpServerEntity connection, int timeoutSeconds, CancellationToken ct) =>
        GuardAsync(connection, () => reader.SchemaAsync(Dialect(connection), ConnectionString(connection), timeoutSeconds, ct));

    public Task<DataRows> QueryAsync(McpServerEntity connection, CheckedDataQuery query, DataSourceCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(call);
        var timeoutSeconds = call.TimeoutSeconds;
        var dialect = Dialect(connection);
        var statement = compiler.Compile(dialect, query);
        return GuardAsync(connection, () => reader.ReadAsync(dialect, ConnectionString(connection), statement, query.Limit, timeoutSeconds, ct));
    }

    private IDataSqlDialect Dialect(McpServerEntity connection) =>
        dialects.FirstOrDefault(d => string.Equals(d.Provider, connection.Provider, StringComparison.OrdinalIgnoreCase))
        ?? throw new DataSourceException($"Connection '{connection.Id}' names provider '{connection.Provider}', which no connector reads.");

    private string ConnectionString(McpServerEntity connection) =>
        (string.IsNullOrWhiteSpace(connection.AuthSecret) ? null : secrets.Resolve(connection.AuthSecret))
        ?? throw new DataSourceException($"Connection '{connection.Id}' has no readable connection string in secret '{connection.AuthSecret}'.");

    private async Task<T> GuardAsync<T>(McpServerEntity connection, Func<Task<T>> read)
    {
        try
        {
            return await read();
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException or OperationCanceledException or ArgumentException)
        {
            logger.LogWarning(ex, "Reading connection {Connection} failed", connection.Id);
            throw new DataSourceException($"Connection '{connection.Id}' did not answer: {Kind(ex)}.", ex);
        }
    }

    private static string Kind(Exception ex) => ex switch
    {
        OperationCanceledException => "the query ran past data_layer.query_timeout_seconds or was cancelled",
        ArgumentException => "its connection string does not parse",
        DbException db => $"the source refused the query ({db.GetType().Name})",
        _ => "the connection could not be opened",
    };
}
