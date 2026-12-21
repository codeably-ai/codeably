using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-20-7534d: a person's consents that one PoC reads a delegated connection with their access — given,
/// withdrawn, asked for and listed. Connection names compare case-insensitively like every catalog name.</summary>
public sealed class DelegatedConsentRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    public Task<bool> HasAsync(string principal, string connection, long pocId, CancellationToken ct) =>
        Of(principal, connection).AnyAsync(c => c.PocId == pocId, ct);

    public async Task<IReadOnlyList<DelegatedConsent>> OfAsync(string principal, CancellationToken ct) =>
        await unitOfWork.Set<DelegatedConsent>().AsNoTracking().Where(c => c.Principal == principal).ToListAsync(ct);

    /// <summary>Records the consent; a consent already given (also by a concurrent request) stays as it is.</summary>
    public async Task AddAsync(string principal, string connection, long pocId, long atTicks, CancellationToken ct)
    {
        if (await HasAsync(principal, connection, pocId, ct)) return;
        var entry = unitOfWork.Add(new DelegatedConsent { Principal = principal, Connection = connection, PocId = pocId, AtTicks = atTicks });
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (violations.IsUniqueViolation(ex))
        {
            entry.State = EntityState.Detached;
        }
    }

    /// <summary>Withdraws the consent; false when none was given.</summary>
    public async Task<bool> RemoveAsync(string principal, string connection, long pocId, CancellationToken ct) =>
        await Of(principal, connection).Where(c => c.PocId == pocId).ExecuteDeleteAsync(ct) > 0;

    private IQueryable<DelegatedConsent> Of(string principal, string connection)
    {
        var lowered = connection.ToLowerInvariant();
        return unitOfWork.Set<DelegatedConsent>().Where(c => c.Principal == principal && c.Connection.ToLower() == lowered);
    }
}
