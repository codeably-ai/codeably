using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using Npgsql;

namespace AgentSmith.Infrastructure.Persistence.Services.PocDatabases;

/// <summary>2026-12-07-77d3b: PoC schemas and roles on Postgres — the schema owned by a login role of its own name whose
/// search_path is that schema; CREATE on public is revoked from PUBLIC, and CONNECT and TEMP on the database, which each
/// PoC role is granted CONNECT on again.</summary>
public sealed class PostgresPocDatabaseProvisioner : IPocDatabaseProvisioner
{
    private const int DefaultPort = 5432; // not a limit: Postgres's default port when the connection string names none

    public string Provider => PocDatabaseProviders.Postgres;

    public async Task<string> VersionAsync(string adminConnection, CancellationToken ct)
    {
        await using var connection = await OpenAsync(adminConnection, ct);
        return Convert.ToString(await Scalar(connection, PostgresPocDatabaseSql.Version, null, ct)) ?? string.Empty;
    }

    public async Task EnsureAsync(string adminConnection, PocDatabaseNames names, string password, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(names);
        PocDatabasePasswordRule.Guard(password);
        await using var connection = await OpenAsync(adminConnection, ct);
        var role = await RoleExistsAsync(connection, names, ct) ? PostgresPocDatabaseSql.AlterRole : PostgresPocDatabaseSql.CreateRole;
        var database = Quoted(Convert.ToString(await Scalar(connection, PostgresPocDatabaseSql.Database, null, ct))!);
        await ExecuteAsync(connection, Format(role, names, password, database), ct);
        await ExecuteAsync(connection, Format(PostgresPocDatabaseSql.Ensure, names, password, database), ct);
    }

    public async Task DropAsync(string adminConnection, PocDatabaseNames names, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(names);
        await using var connection = await OpenAsync(adminConnection, ct);
        var sql = await RoleExistsAsync(connection, names, ct) ? PostgresPocDatabaseSql.DropOwned : PostgresPocDatabaseSql.DropSchema;
        await ExecuteAsync(connection, Format(sql, names, null, null), ct);
    }

    public string Url(string adminConnection, PocDatabaseNames names, string password)
    {
        ArgumentNullException.ThrowIfNull(names);
        PocDatabasePasswordRule.Guard(password);
        var admin = new NpgsqlConnectionStringBuilder(adminConnection);
        var port = admin.Port > 0 ? admin.Port : DefaultPort;
        var database = admin.Database ?? admin.Username ?? string.Empty;
        return $"postgres://{names.Login}:{password}@{admin.Host}:{port}/{Uri.EscapeDataString(database)}";
    }

    private static async Task<bool> RoleExistsAsync(NpgsqlConnection connection, PocDatabaseNames names, CancellationToken ct) =>
        Convert.ToInt64(await Scalar(connection, PostgresPocDatabaseSql.RoleExists, names.Login, ct)) > 0;

    private static string Format(string sql, PocDatabaseNames names, string? password, string? database) =>
        string.Format(System.Globalization.CultureInfo.InvariantCulture, sql,
            Quoted(names.Schema), Quoted(names.Login), password is null ? string.Empty : $"'{password}'", database ?? string.Empty);

    private static string Quoted(string identifier) => "\"" + identifier.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    private static async Task<object?> Scalar(NpgsqlConnection connection, string sql, string? login, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        if (login is not null) command.Parameters.AddWithValue("login", login);
        return await command.ExecuteScalarAsync(ct);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken ct)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(ct);
    }

    private static async Task<NpgsqlConnection> OpenAsync(string adminConnection, CancellationToken ct)
    {
        var connection = new NpgsqlConnection(adminConnection);
        await connection.OpenAsync(ct);
        return connection;
    }
}
