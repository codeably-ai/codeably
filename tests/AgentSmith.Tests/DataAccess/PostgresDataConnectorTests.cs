using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Services.Data;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Testcontainers.PostgreSql;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534c, on a real Postgres: the connector lists the source's tables, reads a checked query with its
/// values bound (a hostile value is data, not SQL), says when more rows exist, and its transaction refuses a write.</summary>
[Trait("Category", "NeedsDocker")]
public sealed class PostgresDataConnectorTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _server = new PostgreSqlBuilder().WithDatabase("shop").Build();
    private static readonly ConnectionSliceTable Orders = new("public.orders", ["id", "customer"], []);
    private DatabaseDataConnector _connector = null!;
    private string _admin = string.Empty;

    public async Task InitializeAsync()
    {
        await _server.StartAsync();
        _admin = _server.GetConnectionString();
        await ExecuteAsync("CREATE TABLE orders (id int PRIMARY KEY, customer text, placed date); "
            + "INSERT INTO orders VALUES (1, 'Ann', '2026-01-01'), (2, 'Bob', '2026-02-01'), (3, 'Cy', '2026-03-01')");
        var secrets = Mock.Of<ISecretValues>(s => s.Resolve("SHOP_DB") == _admin);
        _connector = new DatabaseDataConnector([new PostgresDataDialect()], new DataSqlCompiler(new DataSqlValues()), new DataSqlReader(),
            secrets, NullLogger<DatabaseDataConnector>.Instance);
    }

    public Task DisposeAsync() => _server.DisposeAsync().AsTask();

    private static McpServerEntity Shop() => new("shop", string.Empty, null, "SHOP_DB", ConnectionTypes.Database, Provider: "postgres", Slice: [Orders]);

    [Fact]
    public async Task Query_BoundValues_AnswerRows_AndSayWhenMoreExist()
    {
        var hostile = new DataFilter("customer", "<>", JsonSerializer.SerializeToElement("x'; DROP TABLE orders; --"));
        var query = new CheckedDataQuery(Orders, ["id", "customer"], [hostile], [new DataOrder("id")], 2, 0);

        var rows = await _connector.QueryAsync(Shop(), query, new DataSourceCall(30), default);

        rows.Rows.Should().HaveCount(2);
        rows.Rows[0].Should().Equal(1, "Ann");
        rows.HasMore.Should().BeTrue();
        (await ScalarAsync("SELECT COUNT(*) FROM orders")).Should().Be(3, "the value was data, never SQL");
    }

    [Fact]
    public async Task Schema_ListsTablesWithColumns()
    {
        var tables = await _connector.SchemaAsync(Shop(), 30, default);

        tables.Should().ContainSingle(t => t.Name == "public.orders").Which.Columns.Select(c => c.Name).Should().Equal("id", "customer", "placed");
    }

    [Fact]
    public async Task ReadOnlyTransaction_RefusesAWrite()
    {
        IDataSqlDialect dialect = new PostgresDataDialect();
        await using var connection = dialect.Connect(_admin);
        await connection.OpenAsync();
        await using var transaction = await dialect.BeginReadOnlyAsync(connection, default);
        await using var command = connection.CreateCommand();
        (command.Transaction, command.CommandText) = (transaction, "DELETE FROM orders");

        await FluentActions.Awaiting(() => command.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()
            .Where(e => e.SqlState == "25006"); // read_only_sql_transaction
    }

    [Fact]
    public async Task Query_UnreadableSecret_FailsNamingTheConnection()
    {
        var connection = Shop() with { AuthSecret = "MISSING" };

        await FluentActions.Awaiting(() => _connector.QueryAsync(connection, new CheckedDataQuery(Orders, ["id"], [], [], 1, 0), new DataSourceCall(30), default))
            .Should().ThrowAsync<DataSourceException>().WithMessage("*'shop'*MISSING*");
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var db = new NpgsqlConnection(_admin);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<long> ScalarAsync(string sql)
    {
        await using var db = new NpgsqlConnection(_admin);
        await db.OpenAsync();
        await using var command = new NpgsqlCommand(sql, db);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }
}
