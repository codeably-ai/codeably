using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace AgentSmith.Tests.Persistence;

/// <summary>
/// 2026-12-06-d153e: a binding open before the upgrade belongs to a run a chat command started, whose answers came from
/// the thread in ways that are gone; the migration closes it, and leaves a closed one as it was.
/// </summary>
[Collection(RelationalStoreCollection.Name)]
public sealed class ChatRunBindingCloseMigrationTests : IDisposable
{
    private const string MigrationBefore = "AddFrontDeskThreads";
    private const string Updated = "'2026-12-01 10:00:00+00:00'";
    private const string Closed = "'2026-11-30 09:00:00+00:00'";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ChatRunBindingCloseMigrationTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Migration_LegacyOpenBinding_IsClosed()
    {
        await using var db = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore);
        await InsertAsync(db, "run-open", "NULL");
        await InsertAsync(db, "run-closed", Closed);

        await migrator.MigrateAsync();

        var rows = await db.Set<ChatRunBinding>().AsNoTracking().OrderBy(b => b.RunId).ToListAsync();
        rows.Should().OnlyContain(b => b.ClosedAt != null);
        rows.Single(b => b.RunId == "run-open").ClosedAt.Should().Be(DateTimeOffset.Parse("2026-12-01 10:00:00+00:00"));
        rows.Single(b => b.RunId == "run-closed").ClosedAt.Should().Be(DateTimeOffset.Parse("2026-11-30 09:00:00+00:00"));
    }

    private static Task InsertAsync(AgentSmithDbContext db, string runId, string closedAt) =>
        db.Database.ExecuteSqlRawAsync("INSERT INTO ChatRunBindings (RunId, Platform, ChannelId, RequestedBy, ClosedAt, CreatedAt, UpdatedAt) "
            + $"VALUES ('{runId}', 'slack', 'C1', 'U1', {closedAt}, {Updated}, {Updated})");
}
