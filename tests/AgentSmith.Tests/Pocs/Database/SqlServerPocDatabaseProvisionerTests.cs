using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Services.PocDatabases;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b, on a real SQL Server: a PoC login works in its own schema, cannot list or read another
/// schema's tables, and Drop removes schema and login; Ensure runs twice.</summary>
[Trait("Category", "NeedsDocker")]
public sealed class SqlServerPocDatabaseProvisionerTests : IAsyncLifetime
{
    private const string Password = "PocPassw0rdA1b2c3";
    private readonly MsSqlContainer _server = new MsSqlBuilder().Build();
    private readonly SqlServerPocDatabaseProvisioner _provisioner = new();
    private string _admin = string.Empty;

    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        _admin = new SqlConnectionStringBuilder(_server.GetConnectionString()) { InitialCatalog = "master" }.ConnectionString;
        await ExecuteAsync(_admin, "CREATE DATABASE pocs");
        _admin = new SqlConnectionStringBuilder(_admin) { InitialCatalog = "pocs" }.ConnectionString;
    }

    public Task DisposeAsync() => _server.DisposeAsync().AsTask();

    [Fact]
    public async Task Ensure_TwoPocs_EachLoginSeesOnlyItsOwnSchema_AndDropRemovesBoth()
    {
        var (a, b) = (PocDatabaseNames.For("a-app"), PocDatabaseNames.For("b-app"));
        await _provisioner.EnsureAsync(_admin, a, Password, default);
        await _provisioner.EnsureAsync(_admin, a, Password, default);
        await _provisioner.EnsureAsync(_admin, b, Password, default);
        await ExecuteAsync(As(a), "CREATE TABLE todos (id int PRIMARY KEY); INSERT INTO todos VALUES (1)");

        (await ScalarAsync(As(a), "SELECT COUNT(*) FROM todos")).Should().Be(1);
        (await ScalarAsync(As(b), "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = 'poc_a_app'")).Should().Be(0);
        (await ScalarAsync(As(b), "SELECT COUNT(*) FROM sys.tables WHERE SCHEMA_NAME(schema_id) = 'poc_a_app'")).Should().Be(0);
        await FluentActions.Awaiting(() => ScalarAsync(As(b), "SELECT COUNT(*) FROM poc_a_app.todos")).Should().ThrowAsync<SqlException>();

        SqlConnection.ClearAllPools();
        await _provisioner.DropAsync(_admin, a, default);
        await _provisioner.DropAsync(_admin, a, default);

        (await ScalarAsync(_admin, "SELECT COUNT(*) FROM sys.schemas WHERE name = 'poc_a_app'")).Should().Be(0);
        (await ScalarAsync(_admin, "SELECT COUNT(*) FROM sys.server_principals WHERE name = 'poc_a_app'")).Should().Be(0);
        (await ScalarAsync(_admin, "SELECT COUNT(*) FROM sys.schemas WHERE name = 'poc_b_app'")).Should().Be(1);
    }

    [Fact]
    public async Task Version_ReadsTheServersVersionLine() =>
        (await _provisioner.VersionAsync(_admin, default)).Should().StartWith("Microsoft SQL Server");

    private string As(PocDatabaseNames names) =>
        new SqlConnectionStringBuilder(_admin) { UserID = names.Login, Password = Password }.ConnectionString;

    private static async Task ExecuteAsync(string connection, string sql)
    {
        await using var db = new SqlConnection(connection);
        await db.OpenAsync();
        await using var command = new SqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<int> ScalarAsync(string connection, string sql)
    {
        await using var db = new SqlConnection(connection);
        await db.OpenAsync();
        await using var command = new SqlCommand(sql, db);
        return Convert.ToInt32(await command.ExecuteScalarAsync());
    }
}
