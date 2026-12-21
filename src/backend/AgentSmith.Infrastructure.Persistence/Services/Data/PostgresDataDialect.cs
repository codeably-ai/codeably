using System.Data.Common;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using Npgsql;
using NpgsqlTypes;

namespace AgentSmith.Infrastructure.Persistence.Services.Data;

/// <summary>
/// 2026-12-20-7534c: Postgres's half of a data read — "quoted" identifiers, LIMIT/OFFSET paging and a READ ONLY transaction,
/// in which the server itself refuses any write. A string value is sent untyped, so the server reads it as the column's
/// type (a date, a number) the way a literal would be.
/// </summary>
public sealed class PostgresDataDialect : IDataSqlDialect
{
    public string Provider => PocDatabaseProviders.Postgres;

    public string Quote(string identifier, bool dotted) =>
        dotted ? string.Join(".", identifier.Split('.').Select(Part)) : Part(identifier);

    public string Page(string orderBy, string limitParameter, string offsetParameter) =>
        (orderBy.Length == 0 ? string.Empty : " ORDER BY " + orderBy) + $" LIMIT {limitParameter} OFFSET {offsetParameter}";

    public DbParameter Parameter(string name, object? value) => value is string text
        ? new NpgsqlParameter(name, NpgsqlDbType.Unknown) { Value = text }
        : new NpgsqlParameter(name, value ?? DBNull.Value);

    public DbConnection Connect(string connectionString) => new NpgsqlConnection(connectionString);

    public async Task<DbTransaction> BeginReadOnlyAsync(DbConnection connection, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(connection);
        var transaction = await connection.BeginTransactionAsync(ct);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SET TRANSACTION READ ONLY";
        await command.ExecuteNonQueryAsync(ct);
        return transaction;
    }

    private static string Part(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
