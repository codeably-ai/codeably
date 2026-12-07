using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-06-d153a: the link codes over a scoped unit of work. Expiry is compared on the client: SQLite cannot compare a
/// DateTimeOffset in SQL, and an account holds a code or two. 2026-12-07-8c7f: a code is confirmed once — an update
/// conditioned on no confirmation yet, so of two confirmers one wins — and completed once, by a delete conditioned on
/// the confirmation's hash; every comparison against it first reserves an attempt in one conditional update.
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

    /// <summary>Whether the account holds a code — or a pending confirmation — that still works.</summary>
    public async Task<bool> HasLiveAsync(string platform, string chatUserId, DateTimeOffset now, CancellationToken ct) =>
        (await OfAccount(platform, chatUserId).AsNoTracking().ToListAsync(ct)).Any(r => r.ExpiresAt > now);

    /// <summary>The code's row while it works and is not yet confirmed, left in place; null otherwise.</summary>
    public async Task<ChatLinkCode?> FindLiveAsync(string codeHash, DateTimeOffset now, CancellationToken ct) =>
        await ByHash(codeHash).AsNoTracking().FirstOrDefaultAsync(ct) is { ConfirmationHash: null } row && row.ExpiresAt > now
            ? row : null;

    /// <summary>Turns a working, unconfirmed code into a pending confirmation; the row as it was, or null when another
    /// confirmation won, or the code is unknown or expired.</summary>
    public async Task<ChatLinkCode?> ConfirmAsync(
        string codeHash, string confirmationHash, string grant, DateTimeOffset now, DateTimeOffset expiresAt, CancellationToken ct)
    {
        if (await FindLiveAsync(codeHash, now, ct) is not { } row) return null;
        var written = await ByHash(codeHash).Where(r => r.ConfirmationHash == null).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.ConfirmationHash, confirmationHash).SetProperty(r => r.Grant, grant)
            .SetProperty(r => r.ConfirmationAttempts, 0).SetProperty(r => r.ExpiresAt, expiresAt)
            .SetProperty(r => r.UpdatedAt, now), ct);
        return written == 1 ? row : null;
    }

    /// <summary>The account's pending confirmation while it works; null when there is none.</summary>
    public async Task<ChatLinkCode?> FindPendingAsync(string platform, string chatUserId, DateTimeOffset now, CancellationToken ct) =>
        (await OfAccount(platform, chatUserId).Where(r => r.ConfirmationHash != null).AsNoTracking().ToListAsync(ct))
        .FirstOrDefault(r => r.ExpiresAt > now);

    /// <summary>Spends one attempt on the confirmation; false when its attempts are used up or it is gone.</summary>
    public async Task<bool> ReserveAttemptAsync(string codeHash, int maxAttempts, CancellationToken ct) =>
        await ByHash(codeHash).Where(r => r.ConfirmationHash != null && r.ConfirmationAttempts < maxAttempts)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ConfirmationAttempts, r => r.ConfirmationAttempts + 1), ct) == 1;

    /// <summary>The attempts spent on the confirmation, or null when it is gone.</summary>
    public Task<int?> AttemptsAsync(string codeHash, CancellationToken ct) =>
        ByHash(codeHash).Select(r => (int?)r.ConfirmationAttempts).FirstOrDefaultAsync(ct);

    /// <summary>Removes the confirmation the hash names; false when another completion took it first.</summary>
    public async Task<bool> TakeConfirmedAsync(string codeHash, string confirmationHash, CancellationToken ct) =>
        await ByHash(codeHash).Where(r => r.ConfirmationHash == confirmationHash).ExecuteDeleteAsync(ct) == 1;

    /// <summary>Drops a code that never reached its account, or a confirmation whose attempts are used up.</summary>
    public Task RemoveAsync(string codeHash, CancellationToken ct) => ByHash(codeHash).ExecuteDeleteAsync(ct);

    private IQueryable<ChatLinkCode> ByHash(string codeHash) =>
        unitOfWork.Set<ChatLinkCode>().Where(r => r.CodeHash == codeHash);

    private IQueryable<ChatLinkCode> OfAccount(string platform, string chatUserId)
    {
        var key = platform.ToLowerInvariant();
        return unitOfWork.Set<ChatLinkCode>().Where(r => r.Platform == key && r.ChatUserId == chatUserId);
    }
}
