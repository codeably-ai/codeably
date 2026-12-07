using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Services.PocDatabases;
using FluentAssertions;
using Npgsql;
using Testcontainers.PostgreSql;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b, on a real Postgres: a PoC role works in its own schema, cannot list (information_schema) or
/// read another schema's tables nor create in public, and Drop removes schema and role; Ensure runs twice.</summary>
[Trait("Category", "NeedsDocker")]
public sealed class PostgresPocDatabaseProvisionerTests : IAsyncLifetime
{
    private const string Password = "PocPassw0rdA1b2c3";
    private readonly PostgreSqlContainer _server = new PostgreSqlBuilder().WithDatabase("pocs").Build();
    private readonly PostgresPocDatabaseProvisioner _provisioner = new();
    private string _admin = string.Empty;

    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        _admin = _server.GetConnectionString();
    }

    public Task DisposeAsync() => _server.DisposeAsync().AsTask();

    [Fact]
    public async Task Ensure_TwoPocs_EachRoleSeesOnlyItsOwnSchema_AndDropRemovesBoth()
    {
        var (a, b) = (PocDatabaseNames.For("a-app"), PocDatabaseNames.For("b-app"));
        await _provisioner.EnsureAsync(_admin, a, Password, default);
        await _provisioner.EnsureAsync(_admin, a, Password, default);
        await _provisioner.EnsureAsync(_admin, b, Password, default);
        await ExecuteAsync(As(a), "CREATE TABLE todos (id int PRIMARY KEY); INSERT INTO todos VALUES (1)");

        (await ScalarAsync(As(a), "SELECT COUNT(*) FROM poc_a_app.todos")).Should().Be(1);
        (await ScalarAsync(As(b), "SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = 'poc_a_app'")).Should().Be(0);
        await FluentActions.Awaiting(() => ScalarAsync(As(b), "SELECT COUNT(*) FROM poc_a_app.todos")).Should().ThrowAsync<PostgresException>();
        await FluentActions.Awaiting(() => ExecuteAsync(As(b), "CREATE TABLE public.stray (id int)")).Should().ThrowAsync<PostgresException>();

        NpgsqlConnection.ClearAllPools();
        await _provisioner.DropAsync(_admin, a, default);
        await _provisioner.DropAsync(_admin, a, default);

        (await ScalarAsync(_admin, "SELECT COUNT(*) FROM pg_namespace WHERE nspname = 'poc_a_app'")).Should().Be(0);
        (await ScalarAsync(_admin, "SELECT COUNT(*) FROM pg_roles WHERE rolname = 'poc_a_app'")).Should().Be(0);
        (await ScalarAsync(_admin, "SELECT COUNT(*) FROM pg_namespace WHERE nspname = 'poc_b_app'")).Should().Be(1);
    }

    [Fact]
    public async Task Version_ReadsTheServersVersionLine() =>
        (await _provisioner.VersionAsync(_admin, default)).Should().StartWith("PostgreSQL");

    private string As(PocDatabaseNames names) =>
        new NpgsqlConnectionStringBuilder(_admin) { Username = names.Login, Password = Password }.ConnectionString;

    private static async Task ExecuteAsync(string connection, string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<long> ScalarAsync(string connection, string sql)
    {
        await using var db = new NpgsqlConnection(connection);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }
}
