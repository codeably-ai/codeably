using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Services.Data;
using FluentAssertions;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534c: a checked query as one SELECT — every value a parameter, every identifier the slice's own
/// spelling, quoted by the provider; a name the slice does not hold never reaches the statement.</summary>
public sealed class DataSqlCompilerTests
{
    private static readonly ConnectionSliceTable Orders = new("dbo.orders", ["id", "customer", "email"], ["email"]);
    private readonly DataSqlCompiler _compiler = new(new DataSqlValues());

    private static CheckedDataQuery Query(IReadOnlyList<string> columns, params DataFilter[] filters) =>
        new(Orders, columns, filters, [new DataOrder("ID", true)], 50, 10);

    private static DataFilter Filter(string column, string op, object? value) =>
        new(column, op, JsonSerializer.SerializeToElement(value));

    private static readonly DataFilter[] Hostile =
    [
        Filter("customer", "=", "x'; DROP TABLE orders; --"), Filter("id", "in", new[] { 1, 2 }), Filter("customer", "like", "A%"),
        Filter("id", ">=", 3.5),
    ];

    [Fact]
    public void SqlServerDataConnector_Compile_ParameterisesEveryValue()
    {
        var statement = _compiler.Compile(new SqlServerDataDialect(), Query(["id", "Customer"], Hostile));

        statement.Text.Should().Be("SELECT [id], [customer] FROM [dbo].[orders] WHERE [customer] = @p0 AND [id] IN (@p1, @p2) AND [customer] LIKE @p3 AND [id] >= @p4 ORDER BY [id] DESC OFFSET @offset ROWS FETCH NEXT @limit ROWS ONLY");
        statement.Text.Should().NotContain("DROP").And.NotContain("A%");
        statement.Parameters.Select(p => p.Value).Should().Equal("x'; DROP TABLE orders; --", 1L, 2L, "A%", 3.5m, 51, 10);
    }

    [Fact]
    public void PostgresDataConnector_Compile_ParameterisesEveryValue()
    {
        var statement = _compiler.Compile(new PostgresDataDialect(), Query(["id", "customer"], Hostile));

        statement.Text.Should().Be("SELECT \"id\", \"customer\" FROM \"dbo\".\"orders\" WHERE \"customer\" = @p0 AND \"id\" IN (@p1, @p2) AND \"customer\" LIKE @p3 AND \"id\" >= @p4 ORDER BY \"id\" DESC LIMIT @limit OFFSET @offset");
        statement.Parameters.Select(p => p.Value).Should().Equal("x'; DROP TABLE orders; --", 1L, 2L, "A%", 3.5m, 51, 10);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("id]; DROP TABLE orders; --")]
    [InlineData("\"id\"")]
    public void DataConnector_IdentifierOutsideSlice_NeverReachesSql(string column)
    {
        IDataSqlDialect dialect = new SqlServerDataDialect();

        FluentActions.Invoking(() => _compiler.Compile(dialect, Query([column]))).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => _compiler.Compile(dialect, Query(["id"], Filter(column, "=", 1)))).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => _compiler.Compile(dialect, new CheckedDataQuery(Orders, ["id"], [], [new DataOrder(column)], 1, 0)))
            .Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Compile_IsNullAndEmptyIn_NeedNoValue()
    {
        var statement = _compiler.Compile(new PostgresDataDialect(), Query(["id"],
            new DataFilter("email", "is_null"), Filter("customer", "is_null", false), Filter("id", "in", Array.Empty<int>())));

        statement.Text.Should().Contain("\"email\" IS NULL AND \"customer\" IS NOT NULL AND 1 = 0");
    }

    [Fact]
    public void Quote_DoublesTheClosingQuote()
    {
        new SqlServerDataDialect().Quote("a]b", false).Should().Be("[a]]b]");
        new PostgresDataDialect().Quote("a\"b", false).Should().Be("\"a\"\"b\"");
    }
}
