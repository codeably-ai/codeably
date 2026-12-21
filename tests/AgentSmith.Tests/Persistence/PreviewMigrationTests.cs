using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Extensions;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace AgentSmith.Tests.Persistence;

/// <summary>
/// 2026-12-21-20d2: AddPreviews copies a PoC's six Pocs.Preview* values into one Previews row of kind 'poc' and leaves a PoC
/// with none without a row; the columns stay (old replicas still read them); going down puts the values back. Proven on the
/// SQLite set here, on SQL Server and PostgreSQL when a server is handed to the suite, and by every set's script always.
/// </summary>
[Collection(RelationalStoreCollection.Name)]
public sealed class PreviewMigrationTests : IDisposable
{
    private const string Before = "AddA2aPushConfigs";
    private const string Migration = "AddPreviews";
    private const string Stamp = "'2026-12-01 00:00:00+00:00'";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public PreviewMigrationTests() => _connection.Open();

    public void Dispose() => _connection.Dispose();

    [Fact]
    public async Task PocWithPreviewValues_CopiedToOneRow()
    {
        await using var db = Sqlite();
        await SeedOldShapeAsync(db, Quoting.Ansi);

        await db.GetService<IMigrator>().MigrateAsync(Migration);

        await ExpectCopiedAsync(db);
        (await ScalarAsync("SELECT PreviewOrigin FROM Pocs WHERE Id = 1")).Should().Be("https://dashboard.example.internal", "the columns stay");
    }

    [Fact]
    public async Task PocWithoutPreview_NoRow()
    {
        await using var db = Sqlite();
        await SeedOldShapeAsync(db, Quoting.Ansi);

        await db.GetService<IMigrator>().MigrateAsync(Migration);

        (await db.Set<Preview>().AsNoTracking().AnyAsync(p => p.PocId == 2)).Should().BeFalse();
        (await db.Set<Preview>().AsNoTracking().Select(p => p.PocId).ToListAsync()).Should().Equal(1L, 3L);
    }

    [Fact]
    public async Task Down_PutsARowWrittenAfterTheUpgradeBackOnItsPoc()
    {
        await using var db = Sqlite();
        var migrator = db.GetService<IMigrator>();
        await SeedOldShapeAsync(db, Quoting.Ansi);
        await migrator.MigrateAsync(Migration);
        await db.Database.ExecuteSqlRawAsync("UPDATE Previews SET State = 'asleep', RunId = 'sleep-1' WHERE PocId = 1");

        await migrator.MigrateAsync(Before);

        (await ScalarAsync("SELECT PreviewState || '|' || PreviewRunId || '|' || PreviewTemplateVersion FROM Pocs WHERE Id = 1"))
            .Should().Be("asleep|sleep-1|1.2.0");
        (await ScalarAsync("SELECT count(*) FROM sqlite_master WHERE name = 'Previews'")).Should().Be("0");
    }

    [Fact]
    public void PreviewMigration_EveryProvidersScript_CopiesTheValues_AndDropsNoColumn()
    {
        foreach (var provider in new[] { PersistenceProvider.Sqlite, PersistenceProvider.SqlServer, PersistenceProvider.Postgresql })
        {
            using var db = new AgentSmithDbContext(Options(provider, PlaceholderFor(provider)));
            var id = db.Database.GetMigrations().Single(m => m.EndsWith("_" + Migration, StringComparison.Ordinal));
            var previous = db.Database.GetMigrations().TakeWhile(m => m != id).Last();

            var script = db.GetService<IMigrator>().GenerateScript(previous, id);

            script.Should().Contain("INSERT INTO").And.Contain("Previews").And.Contain("PreviewRendered", $"{provider} copies the values");
            script.Should().NotContain("DROP COLUMN", $"{provider} keeps the columns for the replicas of the release before");
        }
    }

    [RequiresSqlServerFact]
    public async Task PocWithPreviewValues_CopiedToOneRow_OnSqlServer()
    {
        var connection = new SqlConnectionStringBuilder(RequiresSqlServerFactAttribute.ConnectionString)
        {
            InitialCatalog = $"agentsmith_preview_{Guid.NewGuid():N}"[..32],
        }.ConnectionString;
        await OnServerAsync(PersistenceProvider.SqlServer, connection, Quoting.SqlServer);
    }

    [RequiresPostgresFact]
    public async Task PocWithPreviewValues_CopiedToOneRow_OnPostgres()
    {
        var connection = new NpgsqlConnectionStringBuilder(RequiresPostgresFactAttribute.ConnectionString)
        {
            Database = $"agentsmith_preview_{Guid.NewGuid():N}"[..40],
        }.ConnectionString;
        await OnServerAsync(PersistenceProvider.Postgresql, connection, Quoting.Ansi);
    }

    private static async Task OnServerAsync(PersistenceProvider provider, string connection, Quoting quoting)
    {
        await using var db = new AgentSmithDbContext(Options(provider, connection));
        try
        {
            await db.GetService<IMigrator>().MigrateAsync(Before);
            await SeedOldShapeAsync(db, quoting);

            await db.GetService<IMigrator>().MigrateAsync(Migration);

            await ExpectCopiedAsync(db);
            (await db.Set<Preview>().AsNoTracking().AnyAsync(p => p.PocId == 2)).Should().BeFalse();
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static async Task ExpectCopiedAsync(AgentSmithDbContext db)
    {
        // 2026-12-20-7534j: the columns a later migration adds do not exist yet at this point, so the read names AddPreviews' own.
        var rows = await db.Set<Preview>().AsNoTracking().OrderBy(p => p.PocId)
            .Select(p => new { p.Kind, p.PocId, p.State, p.ActiveAtTicks, p.TemplateVersion, p.RunId, p.Origin, p.Rendered })
            .ToListAsync();
        rows.Should().HaveCount(2, "one row per PoC that carries any preview value");
        rows[0].Should().BeEquivalentTo(new
        {
            Kind = PreviewKinds.Poc, PocId = 1L, State = PocPreviewStates.Awake, ActiveAtTicks = 638_700_000_000_000_000L,
            TemplateVersion = "1.2.0", RunId = "wake-1", Origin = "https://dashboard.example.internal", Rendered = "shop-preview.poc.example.internal",
        });
        (rows[1].PocId, rows[1].State, rows[1].Origin).Should().Be((3L, (string?)null, "https://other.example.internal"),
            "an origin alone, remembered for a PoC never woken, is a preview value too");
    }

    private AgentSmithDbContext Sqlite()
    {
        var db = new AgentSmithDbContext(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);
        db.GetService<IMigrator>().Migrate(Before);
        return db;
    }

    private static async Task SeedOldShapeAsync(AgentSmithDbContext db, Quoting q)
    {
        await InsertAsync(db, q, 1, "shop", $"{q.Of("PreviewState")}, {q.Of("PreviewActiveAtTicks")}, {q.Of("PreviewTemplateVersion")}, "
            + $"{q.Of("PreviewRunId")}, {q.Of("PreviewOrigin")}, {q.Of("PreviewRendered")}",
            "'awake', 638700000000000000, '1.2.0', 'wake-1', 'https://dashboard.example.internal', 'shop-preview.poc.example.internal'");
        await InsertAsync(db, q, 2, "plain", null, null);
        await InsertAsync(db, q, 3, "draft", q.Of("PreviewOrigin"), "'https://other.example.internal'");
    }

    private static Task InsertAsync(AgentSmithDbContext db, Quoting q, long id, string name, string? columns, string? values)
    {
        var names = new[] { "Id", "Name", "LiveName", "Project", "Target", "Folder", "Branch", "Owner", "OwnerName", "State", "Replicas",
            "Title", "Address", "Extensions", "CreatedAt", "UpdatedAt" };
        var sql = $"INSERT INTO {q.Of("Pocs")} ({string.Join(", ", names.Select(q.Of))}{(columns is null ? "" : ", " + columns)}) VALUES ("
            + $"{id}, '{name}', '{name}', 'poc-ann', 'main', 'pocs/{name}', 'poc/main/{name}', 'ann-sub', 'Ann', 'ready', 1, '{name}', "
            + $"'{name}', 0, {Stamp}, {Stamp}{(values is null ? "" : ", " + values)})";
        return q.IdentityInsert ? db.Database.ExecuteSqlRawAsync($"SET IDENTITY_INSERT [Pocs] ON; {sql}; SET IDENTITY_INSERT [Pocs] OFF;")
            : db.Database.ExecuteSqlRawAsync(sql);
    }

    private async Task<string?> ScalarAsync(string sql)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        return (await command.ExecuteScalarAsync())?.ToString();
    }

    private static DbContextOptions<AgentSmithDbContext> Options(PersistenceProvider provider, string connection)
    {
        var builder = new DbContextOptionsBuilder<AgentSmithDbContext>();
        builder.UseProvider(new PersistenceOptions { Provider = provider, ConnectionString = connection });
        builder.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
        return builder.Options;
    }

    private static string PlaceholderFor(PersistenceProvider provider) => provider switch
    {
        PersistenceProvider.SqlServer => "Server=localhost;Database=x;TrustServerCertificate=True",
        PersistenceProvider.Postgresql => "Host=localhost;Database=x;Username=x;Password=x",
        _ => "Data Source=:memory:",
    };

    private sealed record Quoting(string Open, string Close, bool IdentityInsert)
    {
        public static Quoting Ansi { get; } = new("\"", "\"", false);

        public static Quoting SqlServer { get; } = new("[", "]", true);

        public string Of(string name) => $"{Open}{name}{Close}";
    }
}
