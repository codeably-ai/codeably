using System.Collections.Concurrent;
using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Pocs;

/// <summary>
/// 2026-12-15-1de8c: the import server of <see cref="PocImportFixture"/> where an upload named in <see cref="Vanishing"/>
/// is deleted the moment its revision is written — what a newer upload of the same person did to PoC 26's first import,
/// placed deterministically between the revision and its claim.
/// </summary>
public sealed class PocUploadRaceFixture : PocImportFixture
{
    internal ConcurrentDictionary<string, bool> Vanishing { get; } = new();

    protected override Action<IServiceCollection>? Services => services =>
    {
        base.Services!(services);
        services.ConfigureDbContext<AgentSmithDbContext>(b => b.AddInterceptors(new VanishOnRevision(Vanishing)));
    };

    private sealed class VanishOnRevision(ConcurrentDictionary<string, bool> vanishing) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (eventData.Context is { } db)
                foreach (var added in db.ChangeTracker.Entries<PocRevision>().Where(e => e.State == EntityState.Added).ToList())
                    if (vanishing.TryRemove(added.Entity.UploadId, out _))
                        await db.Set<ReferenceFile>().Where(f => f.SetId == added.Entity.UploadId).ExecuteDeleteAsync(cancellationToken);
            return result;
        }
    }
}
