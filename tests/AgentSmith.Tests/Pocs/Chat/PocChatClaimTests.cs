using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: the writer claim — free, kept by its holder, refused naming the holder, lapsed after the idle
/// time, and never lapsed while the conversation's turn runs.</summary>
public sealed class PocChatClaimTests : IDisposable
{
    private const long Now = 1_000_000_000;
    private const long Cutoff = Now - 300;
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"poc-chat-claim-{Guid.NewGuid():N}.db");

    public PocChatClaimTests() => MigratedStoreTemplate.CopyToFile(_path);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public async Task Claim_AFreeConversation_IsTaken_AndKeptByItsHolder()
    {
        await SeedAsync(holder: null, heldAt: null, runId: null);

        (await ClaimAsync("ann")).Won.Should().BeTrue();
        (await ClaimAsync("ann")).Won.Should().BeTrue();
        (await ClaimAsync("bob")).Should().Be(PocChatClaim.HeldBy("ann"));
    }

    [Fact]
    public async Task Claim_AfterTheIdleTime_Lapses()
    {
        await SeedAsync(holder: "ann", heldAt: Cutoff - 1, runId: null);

        (await ClaimAsync("bob")).Won.Should().BeTrue();
    }

    [Fact]
    public async Task Claim_NeverLapsesWhileTheTurnRuns()
    {
        await SeedAsync(holder: "ann", heldAt: Cutoff - 1, runId: "turn-1");
        await using (var db = Db())
        {
            db.Runs.Add(new AgentSmith.Infrastructure.Persistence.Entities.Run { Id = "turn-1", Project = "poc-ann", Pipeline = "poc-build", Status = "running", StartedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }

        (await ClaimAsync("bob")).Should().Be(PocChatClaim.HeldBy("ann"));
    }

    private async Task<PocChatClaim> ClaimAsync(string principal)
    {
        await using var db = Db();
        var runs = new PocRunGateRepository(db, new InitRunRepository(db, TimeProvider.System), TimeProvider.System);
        return await new PocChatClaimRepository(db, runs).ClaimAsync(
            new PocChatClaimRequest("conv-1", principal, Now, Cutoff, TimeSpan.FromMinutes(3)), CancellationToken.None);
    }

    private async Task SeedAsync(string? holder, long? heldAt, string? runId)
    {
        await using var db = Db();
        db.Add(new SpecDialogSession
        {
            SessionId = "conv-1", Platform = "dashboard", ThreadId = "poc-chat-1", ChannelId = "poc-chat-1", UserId = "ann", Project = "poc-ann",
            Origin = SpecDialogOrigin.Poc, HolderId = holder, HeldAtTicks = heldAt, RunningRunId = runId,
        });
        await db.SaveChangesAsync();
    }

    private AgentSmithDbContext Db() =>
        new(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite($"Data Source={_path};Default Timeout=30").Options);
}
