using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-20-7534f: IDataAccessLog over the database, a scope per write — reads of overlapping runs and app calls
/// never share a unit of work.</summary>
public sealed class DbDataAccessLog(IServiceScopeFactory scopes) : IDataAccessLog
{
    public async Task RecordAsync(DataAccessRecord record, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<DataAccessEntryRepository>().AddAsync(record, ct);
    }

    public async Task<int> PurgeAsync(DateTimeOffset olderThan, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DataAccessEntryRepository>().PurgeAsync(olderThan, ct);
    }
}
