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
/// 2026-12-06-d153b: AddChatThreadLinks closes the spec-dialog sessions still open on Slack or Teams — chat is a window
/// onto a dashboard conversation now, and nothing continues a session kept on the chat platform.
/// </summary>
[Collection(RelationalStoreCollection.Name)]
public sealed class ChatSessionCloseMigrationTests : IDisposable
{
    // The last migration before AddChatThreadLinks — the one that closes chat sessions — so the session written here
    // carries every column the entity has by then (the PoC chat series' migrations, 2026-12-07-77d3, sort before both).
    private const string MigrationBefore = "AddChatIdentityLinks";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public ChatSessionCloseMigrationTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task Migration_OpenSlackSession_IsClosed()
    {
        await using var db = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(MigrationBefore);
        foreach (var platform in new[] { "slack", "Teams", "dashboard" }) await InsertAsync(Session(platform));

        await migrator.MigrateAsync();

        var open = await db.Set<SpecDialogSession>().AsNoTracking().ToDictionaryAsync(s => s.Platform, s => s.IsOpen);
        open.Should().Equal(new Dictionary<string, bool> { ["slack"] = false, ["Teams"] = false, ["dashboard"] = true });
    }

    // 2026-12-20-7534h: written with the columns the table HAS at that migration, so a column added later (HumanReview,
    // InvestigationRunId) does not break the write into the older schema.
    private async Task InsertAsync(SpecDialogSession session)
    {
        var columns = new List<string>();
        await using (var pragma = _connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA table_info(SpecDialogSessions)";
            await using var reader = await pragma.ExecuteReaderAsync();
            while (await reader.ReadAsync()) columns.Add(reader.GetString(1));
        }
        var values = columns.Where(c => c != "Id" && typeof(SpecDialogSession).GetProperty(c) is not null)
            .Select(c => (Column: c, Value: typeof(SpecDialogSession).GetProperty(c)!.GetValue(session))).ToList();
        await using var insert = _connection.CreateCommand();
        insert.CommandText = $"INSERT INTO SpecDialogSessions ({string.Join(", ", values.Select(v => v.Column))}) "
            + $"VALUES ({string.Join(", ", values.Select((_, i) => $"$p{i}"))})";
        for (var i = 0; i < values.Count; i++)
            insert.Parameters.AddWithValue($"$p{i}", values[i].Value switch
            {
                null => DBNull.Value,
                DateTimeOffset at => at.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFFzzz", System.Globalization.CultureInfo.InvariantCulture),
                var v => v,
            });
        await insert.ExecuteNonQueryAsync();
    }

    private static SpecDialogSession Session(string platform) => new()
    {
        SessionId = $"s-{platform}", Platform = platform, ChannelId = "C1", ThreadId = $"t-{platform}", UserId = "U1",
        Project = "shop", IsOpen = true, LastActivityAt = DateTimeOffset.UtcNow,
    };
}
