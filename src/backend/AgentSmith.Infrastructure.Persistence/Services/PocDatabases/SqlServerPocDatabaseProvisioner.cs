using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using Microsoft.Data.SqlClient;

namespace AgentSmith.Infrastructure.Persistence.Services.PocDatabases;

/// <summary>2026-12-07-77d3b: PoC schemas and logins on SQL Server — the schema owned by a user of its own name, who may
/// create tables, views, procedures and functions and is granted nothing else, so another schema's tables stay unseen.</summary>
public sealed class SqlServerPocDatabaseProvisioner : IPocDatabaseProvisioner
{
    private const int DefaultPort = 1433; // not a limit: SQL Server's default port when the data source names none

    public string Provider => PocDatabaseProviders.SqlServer;

    public async Task<string> VersionAsync(string adminConnection, CancellationToken ct)
    {
        await using var connection = await OpenAsync(adminConnection, ct);
        await using var command = new SqlCommand(SqlServerPocDatabaseSql.Version, connection);
        var version = Convert.ToString(await command.ExecuteScalarAsync(ct)) ?? string.Empty;
        return version.Split('\n')[0].Trim();
    }

    public Task EnsureAsync(string adminConnection, PocDatabaseNames names, string password, CancellationToken ct)
    {
        PocDatabasePasswordRule.Guard(password);
        return RunAsync(adminConnection, SqlServerPocDatabaseSql.Ensure, names, password, ct);
    }

    public Task DropAsync(string adminConnection, PocDatabaseNames names, CancellationToken ct) =>
        RunAsync(adminConnection, SqlServerPocDatabaseSql.Drop, names, null, ct);

    public string Url(string adminConnection, PocDatabaseNames names, string password)
    {
        ArgumentNullException.ThrowIfNull(names);
        PocDatabasePasswordRule.Guard(password);
        var admin = new SqlConnectionStringBuilder(adminConnection);
        var source = admin.DataSource.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase) ? admin.DataSource[4..] : admin.DataSource;
        var comma = source.IndexOf(',');
        var (host, port) = comma < 0 ? (source, DefaultPort) : (source[..comma], int.Parse(source[(comma + 1)..]));
        return $"mssql://{names.Login}:{password}@{host.Trim()}:{port}/{Uri.EscapeDataString(admin.InitialCatalog)}{TlsQuery(admin)}";
    }

    /// <summary>The TLS the server needed to reach the database is what the PoC needs too: encrypt off and a trusted server
    /// certificate travel from the admin connection into the URL the template reads (encrypt is on unless said off).</summary>
    private static string TlsQuery(SqlConnectionStringBuilder admin)
    {
        var parts = new List<string>(2);
        if (admin.Encrypt == SqlConnectionEncryptOption.Optional) parts.Add("encrypt=false");
        if (admin.TrustServerCertificate) parts.Add("trustServerCertificate=true");
        return parts.Count == 0 ? string.Empty : "?" + string.Join('&', parts);
    }

    private static async Task RunAsync(string adminConnection, string sql, PocDatabaseNames names, string? password, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(names);
        await using var connection = await OpenAsync(adminConnection, ct);
        await using var command = new SqlCommand(sql, connection);
        command.Parameters.AddWithValue("@schema", names.Schema);
        command.Parameters.AddWithValue("@login", names.Login);
        if (password is not null) command.Parameters.AddWithValue("@password", password);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<SqlConnection> OpenAsync(string adminConnection, CancellationToken ct)
    {
        var connection = new SqlConnection(adminConnection);
        await connection.OpenAsync(ct);
        return connection;
    }
}
