using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-15-4d80c: the A2A push config rows — added (saved at once, so the vault values can be keyed by the row's id),
/// counted, listed and found within one conversation (its session, never just the dialog id a later conversation may
/// reuse) for one registrant, and removed by row or by conversation. The vault values are the caller's to remove.
/// </summary>
public sealed class A2aPushConfigRepository(IUnitOfWork unitOfWork)
{
    public async Task<A2aPushConfig> AddAsync(A2aPushConfig row, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        unitOfWork.Add(row);
        await unitOfWork.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>The configs one registrant holds on the conversation, oldest first.</summary>
    public async Task<IReadOnlyList<A2aPushConfig>> OfOwnerAsync(string sessionId, string registrant, CancellationToken ct) =>
        await Of(sessionId, registrant).OrderBy(e => e.Id).ToListAsync(ct);

    public Task<int> CountAsync(string sessionId, string registrant, CancellationToken ct) => Of(sessionId, registrant).CountAsync(ct);

    /// <summary>The registrant's config on the conversation under the client's id; null when they hold none.</summary>
    public Task<A2aPushConfig?> FindAsync(string sessionId, string registrant, string configId, CancellationToken ct) =>
        Of(sessionId, registrant).FirstOrDefaultAsync(e => e.ConfigId == configId, ct);

    /// <summary>The row ids of a conversation's configs, whose vault values go with them.</summary>
    public async Task<IReadOnlyList<long>> IdsOfSessionAsync(string sessionId, CancellationToken ct) =>
        await unitOfWork.Set<A2aPushConfig>().Where(e => e.SessionId == sessionId).Select(e => e.Id).ToListAsync(ct);

    public Task<int> DeleteAsync(long id, CancellationToken ct) =>
        unitOfWork.Set<A2aPushConfig>().Where(e => e.Id == id).ExecuteDeleteAsync(ct);

    public Task<int> DeleteBySessionAsync(string sessionId, CancellationToken ct) =>
        unitOfWork.Set<A2aPushConfig>().Where(e => e.SessionId == sessionId).ExecuteDeleteAsync(ct);

    private IQueryable<A2aPushConfig> Of(string sessionId, string registrant) =>
        unitOfWork.Set<A2aPushConfig>().AsNoTracking().Where(e => e.SessionId == sessionId && e.Registrant == registrant);
}
