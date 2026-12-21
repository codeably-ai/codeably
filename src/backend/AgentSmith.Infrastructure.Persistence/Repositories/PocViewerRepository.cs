using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534e: a PoC's viewers over a scoped unit of work. A typed email is kept lower-cased, so it is matched without a
/// provider's collation; a pin writes the sub only onto a row that has none, so of two first sign-ins one wins.
/// </summary>
public sealed class PocViewerRepository(IUnitOfWork unitOfWork)
{
    /// <summary>The PoC's viewers in the order they were added.</summary>
    public async Task<IReadOnlyList<PocViewer>> ListAsync(long pocId, CancellationToken ct) =>
        await Rows().Where(v => v.PocId == pocId).OrderBy(v => v.AddedAtTicks).ThenBy(v => v.Id).ToListAsync(ct);

    /// <summary>Adds a viewer; false when the PoC already lists that sub or that email.</summary>
    public async Task<bool> AddAsync(PocViewer row, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        row.Email = row.Email?.Trim().ToLowerInvariant();
        var listed = await Rows().AnyAsync(v => v.PocId == row.PocId
            && ((row.Principal != null && v.Principal == row.Principal) || (row.Email != null && v.Email == row.Email)), ct);
        if (listed) return false;
        unitOfWork.Add(row);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Removes a viewer; the removed row, or null when the PoC lists no such viewer.</summary>
    public async Task<PocViewer?> RemoveAsync(long pocId, long viewerId, CancellationToken ct)
    {
        var row = await unitOfWork.Set<PocViewer>().FirstOrDefaultAsync(v => v.PocId == pocId && v.Id == viewerId, ct);
        if (row is null) return null;
        unitOfWork.Remove(row);
        await unitOfWork.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>Pins a typed-email viewer to the sub that first signed in with that email; false when another sign-in
    /// pinned it first.</summary>
    public async Task<bool> PinAsync(long viewerId, string principal, CancellationToken ct) =>
        await unitOfWork.Set<PocViewer>().Where(v => v.Id == viewerId && v.Principal == null)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Principal, principal), ct) == 1;

    /// <summary>Whether the PoC lists this sub as a viewer.</summary>
    public Task<bool> ListsAsync(long pocId, string principal, CancellationToken ct) =>
        Rows().AnyAsync(v => v.PocId == pocId && v.Principal == principal, ct);

    /// <summary>Of these subs, the ones some PoC lists as a viewer.</summary>
    public async Task<IReadOnlySet<string>> ViewersAmongAsync(IReadOnlyCollection<string> principals, CancellationToken ct) =>
        (await Rows().Where(v => v.Principal != null && principals.Contains(v.Principal)).Select(v => v.Principal!).Distinct()
            .ToListAsync(ct)).ToHashSet(StringComparer.Ordinal);

    private IQueryable<PocViewer> Rows() => unitOfWork.Set<PocViewer>().AsNoTracking();
}
