using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534d: the delegated grant rows — one per person and connection, found by the person, made live again by a
/// new Connect, marked expired when the authority refuses its refresh token, and deleted with every consent of the same
/// person and connection. The refresh token itself is the vault's (SecretScope.Delegated).
/// </summary>
public sealed class DelegatedGrantRepository(IUnitOfWork unitOfWork)
{
    public Task<DelegatedGrant?> FindAsync(string principal, string connection, CancellationToken ct)
    {
        var lowered = connection.ToLowerInvariant();
        return unitOfWork.Set<DelegatedGrant>().AsNoTracking()
            .FirstOrDefaultAsync(g => g.Principal == principal && g.Connection.ToLower() == lowered, ct);
    }

    public Task<DelegatedGrant?> FindAsync(long id, CancellationToken ct) =>
        unitOfWork.Set<DelegatedGrant>().AsNoTracking().FirstOrDefaultAsync(g => g.Id == id, ct);

    public async Task<IReadOnlyList<DelegatedGrant>> OfAsync(string principal, CancellationToken ct) =>
        await unitOfWork.Set<DelegatedGrant>().AsNoTracking().Where(g => g.Principal == principal)
            .OrderBy(g => g.Connection).ToListAsync(ct);

    /// <summary>The grant made live with these scopes now; its id, which keys its refresh token.</summary>
    public async Task<long> LiveAsync(string principal, string connection, string scopes, long atTicks, CancellationToken ct)
    {
        var lowered = connection.ToLowerInvariant();
        var row = await unitOfWork.Set<DelegatedGrant>().FirstOrDefaultAsync(g => g.Principal == principal && g.Connection.ToLower() == lowered, ct);
        if (row is null) unitOfWork.Add(row = new DelegatedGrant { Principal = principal, Connection = connection });
        (row.Scopes, row.GrantedAtTicks, row.State) = (scopes, atTicks, DelegatedGrantStates.Live);
        await unitOfWork.SaveChangesAsync(ct);
        return row.Id;
    }

    public Task MarkExpiredAsync(long id, CancellationToken ct) =>
        unitOfWork.Set<DelegatedGrant>().Where(g => g.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.State, DelegatedGrantStates.Expired), ct);

    public Task TouchAsync(long id, long atTicks, CancellationToken ct) =>
        unitOfWork.Set<DelegatedGrant>().Where(g => g.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(g => g.LastUsedAtTicks, atTicks), ct);

    /// <summary>Deletes the grant and every consent of its person over its connection, in one transaction.</summary>
    public async Task DeleteAsync(DelegatedGrant grant, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(grant);
        var lowered = grant.Connection.ToLowerInvariant();
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        await unitOfWork.Set<DelegatedConsent>().Where(c => c.Principal == grant.Principal && c.Connection.ToLower() == lowered).ExecuteDeleteAsync(ct);
        await unitOfWork.Set<DelegatedGrant>().Where(g => g.Id == grant.Id).ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
