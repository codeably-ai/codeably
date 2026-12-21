using System.Data;
using System.Data.Common;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using Microsoft.Data.SqlClient;

namespace AgentSmith.Infrastructure.Persistence.Services.Data;

/// <summary>
/// 2026-12-20-7534c: SQL Server's half of a data read — [bracketed] identifiers, OFFSET/FETCH paging (ordered by nothing
/// when the query names no order) and a transaction the reader always rolls back. A login granted db_datareader only
/// is what keeps the source read-only beyond the single SELECT this layer sends (docs: connections).
/// </summary>
public sealed class SqlServerDataDialect : IDataSqlDialect
{
    public string Provider => PocDatabaseProviders.SqlServer;

    public string Quote(string identifier, bool dotted) =>
        dotted ? string.Join(".", identifier.Split('.').Select(Part)) : Part(identifier);

    public string Page(string orderBy, string limitParameter, string offsetParameter) =>
        $" ORDER BY {(orderBy.Length == 0 ? "(SELECT NULL)" : orderBy)} OFFSET {offsetParameter} ROWS FETCH NEXT {limitParameter} ROWS ONLY";

    public DbParameter Parameter(string name, object? value) => new SqlParameter(name, value ?? DBNull.Value);

    public DbConnection Connect(string connectionString) => new SqlConnection(connectionString);

    public async Task<DbTransaction> BeginReadOnlyAsync(DbConnection connection, CancellationToken ct) =>
        await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

    private static string Part(string name) => "[" + name.Replace("]", "]]", StringComparison.Ordinal) + "]";
}
