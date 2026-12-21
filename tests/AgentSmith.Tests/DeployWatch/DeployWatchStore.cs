using AgentSmith.Contracts.Reviews;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Tests.TestSupport;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.DeployWatch;

/// <summary>2026-12-20-7534i: a migrated SQLite store for the deploy watch's tests — deploy records, approvals, proposals.</summary>
internal sealed class DeployWatchStore : IDisposable
{
    public static readonly DateTimeOffset Settled = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private readonly SqliteConnection _connection = new("Data Source=:memory:");

    public DeployWatchStore()
    {
        _connection.Open();
        using var context = Context();
        MigratedStoreTemplate.CopyInto(context);
        var services = new ServiceCollection();
        services.AddScoped<IUnitOfWork>(_ => Context());
        Scopes = services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();
    }

    public IServiceScopeFactory Scopes { get; }

    public AgentSmithDbContext Context() => new(new DbContextOptionsBuilder<AgentSmithDbContext>().UseSqlite(_connection).Options);

    public DeployWatchRepository Repository() => new(Context());

    public async Task AddAsync(params object[] rows)
    {
        await using var db = Context();
        db.AddRange(rows);
        await db.SaveChangesAsync();
    }

    public async Task<DeployRecord> RecordAsync(string runId)
    {
        await using var db = Context();
        return await db.Set<DeployRecord>().AsNoTracking().SingleAsync(r => r.RunId == runId);
    }

    public static DeployRecord Green(string runId, string environment = "prod", string version = "v2", string? watch = null,
        string? finding = null, long? delivered = null) => new()
    {
        RunId = runId, Project = "p", Context = "api", Environment = environment, Version = version, Delivery = "gitops_pr",
        Repo = "app", Url = "https://host/pr/1", PullRequestState = PrReviewStates.Merged, CiState = CiStates.Green,
        DeliveredAtTicks = delivered ?? Settled.AddMinutes(-5).UtcTicks, SettledAtTicks = Settled.UtcTicks, WatchRunId = watch,
        WatchFindingJson = finding,
    };

    public void Dispose() => _connection.Dispose();
}
