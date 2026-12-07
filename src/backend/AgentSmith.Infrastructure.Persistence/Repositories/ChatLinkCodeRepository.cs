using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-06-d153a: the link codes over a scoped unit of work. A take deletes the code and returns it only when that
/// delete removed it and it had not expired — so of two confirmations of one code, one wins. Expiry is compared on the
/// client: SQLite cannot compare a DateTimeOffset in SQL, and an account holds a code or two.
/// </summary>
public sealed class ChatLinkCodeRepository(IUnitOfWork unitOfWork)
{
    /// <summary>Stores a new code, dropping the account's expired ones.</summary>
    public async Task AddAsync(ChatLinkCode row, DateTimeOffset now, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        row.Platform = row.Platform.ToLowerInvariant();
        var expired = (await OfAccount(row.Platform, row.ChatUserId).ToListAsync(ct)).Where(r => r.ExpiresAt <= now);
        foreach (var old in expired) unitOfWork.Remove(old);
        unitOfWork.Add(row);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>Whether the account holds a code that still works.</summary>
    public async Task<bool> HasLiveAsync(string platform, string chatUserId, DateTimeOffset now, CancellationToken ct) =>
        (await OfAccount(platform, chatUserId).AsNoTracking().ToListAsync(ct)).Any(r => r.ExpiresAt > now);

    /// <summary>The code's row while it still works, left in place; null when unknown, used or expired.</summary>
    public async Task<ChatLinkCode?> FindLiveAsync(string codeHash, DateTimeOffset now, CancellationToken ct) =>
        await ByHash(codeHash).AsNoTracking().FirstOrDefaultAsync(ct) is { } row && row.ExpiresAt > now ? row : null;

    /// <summary>The code's row, removed; null when unknown, taken by another confirmation, or expired.</summary>
    public async Task<ChatLinkCode?> TakeAsync(string codeHash, DateTimeOffset now, CancellationToken ct)
    {
        var row = await ByHash(codeHash).AsNoTracking().FirstOrDefaultAsync(ct);
        if (row is null) return null;
        var taken = await ByHash(codeHash).ExecuteDeleteAsync(ct);
        return taken == 1 && row.ExpiresAt > now ? row : null;
    }

    /// <summary>Drops a code that never reached its account.</summary>
    public Task RemoveAsync(string codeHash, CancellationToken ct) => ByHash(codeHash).ExecuteDeleteAsync(ct);

    private IQueryable<ChatLinkCode> ByHash(string codeHash) =>
        unitOfWork.Set<ChatLinkCode>().Where(r => r.CodeHash == codeHash);

    private IQueryable<ChatLinkCode> OfAccount(string platform, string chatUserId)
    {
        var key = platform.ToLowerInvariant();
        return unitOfWork.Set<ChatLinkCode>().Where(r => r.Platform == key && r.ChatUserId == chatUserId);
    }
}
