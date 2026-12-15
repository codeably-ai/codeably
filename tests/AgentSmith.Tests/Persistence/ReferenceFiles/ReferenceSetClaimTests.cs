using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Extensions;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Persistence.ReferenceFiles;

/// <summary>2026-12-15-1de8c: an import claims its upload, and a newer upload's delete skips a claimed set — on a real
/// server whichever statement reaches the row first: a delete that waited for the claim's lock re-reads the row.</summary>
public sealed class ReferenceSetClaimTests
{
    private const string Session = "poc-upload:claim";

    [Fact]
    public async Task ClaimSet_ThenDeleteUnclaimed_KeepsTheClaimedSet_AGoneSetClaimsNothing()
    {
        await using var store = await ReferenceFileStore.OpenAsync(ReferenceFileStore.Sqlite);
        await using var db = store.Context();
        var sets = new ReferenceSetRepository(db);
        var claimed = (await sets.AddAsync(Session, [Zip()], default)).SetId;
        var other = (await sets.AddAsync(Session, [Zip()], default)).SetId;

        (await sets.ClaimSetAsync(Session, claimed, 7, default)).Should().Be(1);
        (await sets.DeleteUnclaimedSetsExceptAsync(Session, [], default)).Should().Be(1);

        (await sets.FilesAsync(Session, claimed, default)).Should().ContainSingle();
        (await sets.ClaimSetAsync(Session, other, 8, default)).Should().Be(0, "the other upload is gone");
    }

    [RequiresSqlServerFact]
    public async Task ClaimSet_ConcurrentDelete_SqlServer_KeepsClaimed()
    {
        await using var db = await ScratchSqlServer.MigratedAsync(RequiresSqlServerFactAttribute.ConnectionString!, "claim");
        try
        {
            await ClaimRacesDeleteAsync(Options(PersistenceProvider.SqlServer, db.Database.GetConnectionString()!),
                "SELECT COUNT(*) AS [Value] FROM sys.dm_exec_requests WHERE blocking_session_id <> 0");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [RequiresPostgresFact]
    public async Task ClaimSet_ConcurrentDelete_Postgres_KeepsClaimed()
    {
        await using var db = await ScratchPostgres.MigratedAsync(RequiresPostgresFactAttribute.ConnectionString!, "claim");
        try
        {
            await ClaimRacesDeleteAsync(Options(PersistenceProvider.Postgresql, db.Database.GetConnectionString()!),
                "SELECT COUNT(*)::int AS \"Value\" FROM pg_stat_activity WHERE wait_event_type = 'Lock'");
        }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    // The claim holds its row lock uncommitted until the server shows the delete waiting on a lock (<paramref name="waiting"/>
    // counts such sessions); once the claim commits, the delete deletes nothing.
    private static async Task ClaimRacesDeleteAsync(DbContextOptions<AgentSmithDbContext> options, string waiting)
    {
        string setId;
        await using (var seed = new AgentSmithDbContext(options))
            setId = (await new ReferenceSetRepository(seed).AddAsync(Session, [Zip()], default)).SetId;
        await using var claimer = new AgentSmithDbContext(options);
        await using var deleter = new AgentSmithDbContext(options);
        await using var claim = await claimer.Database.BeginTransactionAsync();
        (await new ReferenceSetRepository(claimer).ClaimSetAsync(Session, setId, 7, default)).Should().Be(1);

        var delete = new ReferenceSetRepository(deleter).DeleteUnclaimedSetsExceptAsync(Session, [], default);
        await using var watcher = new AgentSmithDbContext(options);
        var blocked = await TestWaits.ReachedAsync(async () =>
            await watcher.Database.SqlQueryRaw<int>(waiting).SingleAsync() > 0 || delete.IsCompleted) && !delete.IsCompleted;
        await claim.CommitAsync();

        blocked.Should().BeTrue("the delete waits for the claim's row lock");
        (await delete.OrHang("the delete after the claim committed")).Should().Be(0);
        await using var reader = new AgentSmithDbContext(options);
        (await new ReferenceSetRepository(reader).FilesAsync(Session, setId, default)).Should().ContainSingle();
    }

    private static DbContextOptions<AgentSmithDbContext> Options(PersistenceProvider provider, string connection)
    {
        var builder = new DbContextOptionsBuilder<AgentSmithDbContext>();
        builder.UseProvider(new PersistenceOptions { Provider = provider, ConnectionString = connection });
        return builder.Options;
    }

    private static ReferenceFile Zip() => new() { RelativePath = "a.zip", MediaType = "application/zip", Content = [1, 2] };
}
