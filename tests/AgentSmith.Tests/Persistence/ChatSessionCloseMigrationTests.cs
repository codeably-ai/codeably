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
        db.Set<SpecDialogSession>().AddRange(Session("slack"), Session("Teams"), Session("dashboard"));
        await db.SaveChangesAsync();

        await migrator.MigrateAsync();

        var open = await db.Set<SpecDialogSession>().AsNoTracking().ToDictionaryAsync(s => s.Platform, s => s.IsOpen);
        open.Should().Equal(new Dictionary<string, bool> { ["slack"] = false, ["Teams"] = false, ["dashboard"] = true });
    }

    private static SpecDialogSession Session(string platform) => new()
    {
        SessionId = $"s-{platform}", Platform = platform, ChannelId = "C1", ThreadId = $"t-{platform}", UserId = "U1",
        Project = "shop", IsOpen = true, LastActivityAt = DateTimeOffset.UtcNow,
    };
}
