using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Services.PocDatabases;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs.Database;

/// <summary>2026-12-07-77d3b: DB_URL carries the PoC login and the admin connection's host, port and database; a password
/// that is not letters and digits is refused before it could reach SQL.</summary>
public sealed class PocDatabaseUrlTests
{
    private static readonly PocDatabaseNames Names = new PocDatabaseNames("poc_42_todo", "poc_42_todo");

    [Theory]
    [InlineData("Server=tcp:sql.example.internal,14330;Database=pocs;User Id=sa;Password=x", "mssql://poc_42_todo:Pw1@sql.example.internal:14330/pocs")]
    [InlineData("Server=sql.example.internal;Initial Catalog=pocs;User Id=sa;Password=x", "mssql://poc_42_todo:Pw1@sql.example.internal:1433/pocs")]
    [InlineData("Server=sql.example.internal;Database=pocs;User Id=sa;Password=x;TrustServerCertificate=True", "mssql://poc_42_todo:Pw1@sql.example.internal:1433/pocs?trustServerCertificate=true")]
    [InlineData("Server=sql.example.internal;Database=pocs;User Id=sa;Password=x;Encrypt=False", "mssql://poc_42_todo:Pw1@sql.example.internal:1433/pocs?encrypt=false")]
    public void Url_SqlServer_TakesHostPortAndDatabase(string admin, string expected) =>
        new SqlServerPocDatabaseProvisioner().Url(admin, Names, "Pw1").Should().Be(expected);

    [Fact]
    public void Url_Postgres_TakesHostPortAndDatabase() =>
        new PostgresPocDatabaseProvisioner().Url("Host=pg.example.internal;Database=pocs;Username=admin;Password=x", Names, "Pw1")
            .Should().Be("postgres://poc_42_todo:Pw1@pg.example.internal:5432/pocs");

    [Fact]
    public async Task Ensure_APasswordWithAQuote_IsRefusedBeforeAnyConnection()
    {
        await FluentActions.Awaiting(() => new PostgresPocDatabaseProvisioner().EnsureAsync("Host=nowhere", Names, "a'b", default))
            .Should().ThrowAsync<ArgumentException>();
        await FluentActions.Awaiting(() => new SqlServerPocDatabaseProvisioner().EnsureAsync("Server=nowhere", Names, "a'b", default))
            .Should().ThrowAsync<ArgumentException>();
    }
}
