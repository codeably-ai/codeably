using System.Data.Common;

namespace AgentSmith.Infrastructure.Persistence.Contracts;

/// <summary>
/// 2026-12-20-7534c: what one database provider says differently — how an identifier is quoted, how a page of rows is
/// asked for, how a value is bound and how a read-only transaction is opened. The statement itself is composed once,
/// by <see cref="Services.Data.DataSqlCompiler"/>.
/// </summary>
public interface IDataSqlDialect
{
    string Provider { get; }

    /// <summary>The identifier quoted; a table's 'schema.name' quoted part by part.</summary>
    string Quote(string identifier, bool dotted);

    /// <summary>The paging clause after the WHERE clause, ordered by <paramref name="orderBy"/> (empty when none).</summary>
    string Page(string orderBy, string limitParameter, string offsetParameter);

    DbParameter Parameter(string name, object? value);

    DbConnection Connect(string connectionString);

    /// <summary>A transaction in which nothing is written: Postgres's READ ONLY; SQL Server's always rolled back.</summary>
    Task<DbTransaction> BeginReadOnlyAsync(DbConnection connection, CancellationToken ct);
}
