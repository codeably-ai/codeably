using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534a: the PoC sign-in codes over a scoped unit of work. A code is taken once — read, then deleted by its hash,
/// and only the delete that removed the row answers it, so of two exchanges one wins. Expiry is compared on the client:
/// SQLite cannot compare a DateTimeOffset in SQL.
/// </summary>
public sealed class PocSignInCodeRepository(IUnitOfWork unitOfWork)
{
    /// <summary>Stores a new code, dropping the PoC's expired ones.</summary>
    public async Task AddAsync(PocSignInCode row, DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        var rows = await unitOfWork.Set<PocSignInCode>().Where(r => r.PocId == row.PocId).ToListAsync(ct);
        foreach (var old in rows.Where(r => r.ExpiresAt <= now)) unitOfWork.Remove(old);
        unitOfWork.Add(row);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>The code's row, removed; null when it is unknown or another exchange took it first. An expired row is
    /// removed and answered too: the caller refuses it.</summary>
    public async Task<PocSignInCode?> TakeAsync(string codeHash, CancellationToken ct)
    {
        var row = await ByHash(codeHash).AsNoTracking().FirstOrDefaultAsync(ct);
        if (row is null) return null;
        return await ByHash(codeHash).ExecuteDeleteAsync(ct) == 1 ? row : null;
    }

    private IQueryable<PocSignInCode> ByHash(string codeHash) =>
        unitOfWork.Set<PocSignInCode>().Where(r => r.CodeHash == codeHash);
}
