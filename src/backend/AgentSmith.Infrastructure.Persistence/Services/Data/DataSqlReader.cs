using System.Data.Common;
using System.Globalization;
using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Contracts;

namespace AgentSmith.Infrastructure.Persistence.Services.Data;

/// <summary>
/// 2026-12-20-7534c: runs one compiled SELECT inside the dialect's read-only transaction, which is rolled back whatever
/// happened, and reads at most limit + 1 rows: the extra one only says that more exist. A value no JSON answer carries
/// as such (bytes, an interval, a provider's own type) is given as its text.
/// </summary>
public sealed class DataSqlReader
{
    public async Task<DataRows> ReadAsync(
        IDataSqlDialect dialect, string connectionString, DataSqlStatement statement, int limit, int timeoutSeconds, CancellationToken ct)
    {
        await using var connection = dialect.Connect(connectionString);
        await connection.OpenAsync(ct);
        await using var transaction = await dialect.BeginReadOnlyAsync(connection, ct);
        try
        {
            await using var command = connection.CreateCommand();
            (command.Transaction, command.CommandText, command.CommandTimeout) = (transaction, statement.Text, timeoutSeconds);
            command.Parameters.AddRange(statement.Parameters.ToArray());
            await using var reader = await command.ExecuteReaderAsync(ct);
            var columns = Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToList();
            var rows = new List<IReadOnlyList<object?>>();
            while (rows.Count <= limit && await reader.ReadAsync(ct))
                rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(i => Value(reader.GetValue(i)))]);
            return new DataRows(columns, rows.Take(limit).ToList(), rows.Count > limit);
        }
        finally
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
    }

    /// <summary>Every column of every table the login sees, outside the system schemas, as 'schema.table'.</summary>
    public async Task<IReadOnlyList<DataTable>> SchemaAsync(
        IDataSqlDialect dialect, string connectionString, int timeoutSeconds, CancellationToken ct)
    {
        await using var connection = dialect.Connect(connectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        (command.CommandText, command.CommandTimeout) = (SchemaSql, timeoutSeconds);
        await using var reader = await command.ExecuteReaderAsync(ct);
        var columns = new List<(string Table, string Column)>();
        while (await reader.ReadAsync(ct)) columns.Add(($"{reader.GetString(0)}.{reader.GetString(1)}", reader.GetString(2)));
        return [.. columns.GroupBy(c => c.Table, StringComparer.Ordinal)
            .Select(g => new DataTable(g.Key, [.. g.Select(c => new DataColumn(c.Column))]))];
    }

    private const string SchemaSql =
        "SELECT TABLE_SCHEMA, TABLE_NAME, COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS "
        + "WHERE TABLE_SCHEMA NOT IN ('information_schema', 'pg_catalog', 'sys') "
        + "ORDER BY TABLE_SCHEMA, TABLE_NAME, ORDINAL_POSITION";

    private static object? Value(object value) => value switch
    {
        DBNull => null,
        string or bool or byte or short or int or long or float or double or decimal or Guid or DateTime or DateTimeOffset => value,
        byte[] bytes => Convert.ToBase64String(bytes),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture),
    };
}
