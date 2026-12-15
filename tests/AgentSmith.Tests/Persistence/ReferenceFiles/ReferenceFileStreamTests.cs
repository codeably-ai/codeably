using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Extensions;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Tests.Persistence.ReferenceFiles;

/// <summary>2026-12-15-1de8e: a set's files are read with their bytes streamed — whole, in path order, only the set's own —
/// on every provider; a 32 MB upload is the size whose async read took 172 s in a PoC intake before.</summary>
public sealed class ReferenceFileStreamTests
{
    private static readonly byte[] Large = Bytes(32 * 1024 * 1024);

    [Fact]
    public async Task FilesAsync_ASet_ReadsEveryFileWhole_InPathOrder_OnlyItsOwn()
    {
        await using var store = await ReferenceFileStore.OpenAsync(ReferenceFileStore.Sqlite);
        await using var db = store.Context();
        var sets = new ReferenceSetRepository(db);
        var mine = (await sets.AddAsync("s-1", [File("b.zip", Bytes(70_000)), File("a.zip", [1, 2, 3])], default)).SetId;
        await sets.AddAsync("s-1", [File("c.zip", [9])], default);

        var files = await sets.FilesAsync("s-1", mine, default);
        var stranger = await sets.FilesAsync("s-2", mine, default);

        files.Select(f => f.Path).Should().Equal("a.zip", "b.zip");
        files[0].Content.Should().Equal(1, 2, 3);
        files[1].Content.Should().Equal(Bytes(70_000));
        stranger.Should().BeEmpty();
    }

    [RequiresSqlServerFact]
    public async Task FilesAsync_LargeUpload_SqlServer_StreamsItWhole()
    {
        await using var db = await ScratchSqlServer.MigratedAsync(RequiresSqlServerFactAttribute.ConnectionString!, "stream");
        try { await LargeRoundTripAsync(Options(PersistenceProvider.SqlServer, db.Database.GetConnectionString()!)); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    [RequiresPostgresFact]
    public async Task FilesAsync_LargeUpload_Postgres_StreamsItWhole()
    {
        await using var db = await ScratchPostgres.MigratedAsync(RequiresPostgresFactAttribute.ConnectionString!, "stream");
        try { await LargeRoundTripAsync(Options(PersistenceProvider.Postgresql, db.Database.GetConnectionString()!)); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private static async Task LargeRoundTripAsync(DbContextOptions<AgentSmithDbContext> options)
    {
        string setId;
        await using (var writer = new AgentSmithDbContext(options))
            setId = (await new ReferenceSetRepository(writer).AddAsync("poc-upload:large", [File("upload.zip", Large)], default)).SetId;
        await using var reader = new AgentSmithDbContext(options);

        var files = await new ReferenceSetRepository(reader).FilesAsync("poc-upload:large", setId, default);

        files.Should().ContainSingle().Which.Content.Should().Equal(Large);
    }

    private static DbContextOptions<AgentSmithDbContext> Options(PersistenceProvider provider, string connection)
    {
        var builder = new DbContextOptionsBuilder<AgentSmithDbContext>();
        builder.UseProvider(new PersistenceOptions { Provider = provider, ConnectionString = connection });
        return builder.Options;
    }

    private static ReferenceFile File(string path, byte[] content) => new() { RelativePath = path, MediaType = "application/zip", Content = content };

    private static byte[] Bytes(int length) => [.. Enumerable.Range(0, length).Select(i => (byte)(i * 31 % 251))];
}
