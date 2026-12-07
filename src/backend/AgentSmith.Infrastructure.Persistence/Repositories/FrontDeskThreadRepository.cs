using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-06-d153d: the chat threads' front-desk exchanges over a scoped unit of work. A claim is one conditional
/// statement on the thread's row (inserted with the claim when there is none), so of two replicas only one holds a
/// thread; renewing and releasing name the holder's token, so a turn whose claim lapsed and was taken writes nothing.
/// </summary>
public sealed class FrontDeskThreadRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    /// <summary>Takes the thread for a turn until <paramref name="untilTicks"/>; false while another turn holds it.</summary>
    public async Task<bool> TryClaimAsync(
        string platform, string threadId, string token, long untilTicks, DateTimeOffset now, CancellationToken ct)
    {
        var nowTicks = now.UtcTicks;
        if (await Rows(platform, threadId).Where(r => r.ClaimedUntilTicks < nowTicks)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ClaimToken, token).SetProperty(r => r.ClaimedUntilTicks, untilTicks), ct) == 1)
            return true;
        if (await Rows(platform, threadId).AnyAsync(ct)) return false;
        var entry = unitOfWork.Add(new FrontDeskThread
        {
            Platform = platform.ToLowerInvariant(), ThreadId = threadId, LastActivityAt = now,
            ClaimToken = token, ClaimedUntilTicks = untilTicks,
        });
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex) when (violations.IsUniqueViolation(ex))
        {
            entry.State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>Extends the holder's claim; false when it is no longer this token's.</summary>
    public async Task<bool> RenewAsync(string platform, string threadId, string token, long untilTicks, CancellationToken ct) =>
        await Rows(platform, threadId).Where(r => r.ClaimToken == token)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ClaimedUntilTicks, untilTicks), ct) == 1;

    /// <summary>The exchange so far as stored; null when the thread has none.</summary>
    public Task<string?> TranscriptAsync(string platform, string threadId, CancellationToken ct) =>
        Rows(platform, threadId).Select(r => (string?)r.TranscriptJson).FirstOrDefaultAsync(ct);

    /// <summary>Stores the exchange and frees the thread — only while this token holds it; false when it no longer did.</summary>
    public async Task<bool> ReleaseAsync(
        string platform, string threadId, string token, string transcriptJson, DateTimeOffset at, CancellationToken ct) =>
        await Rows(platform, threadId).Where(r => r.ClaimToken == token).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.TranscriptJson, transcriptJson).SetProperty(r => r.LastActivityAt, at)
            .SetProperty(r => r.ClaimToken, string.Empty).SetProperty(r => r.ClaimedUntilTicks, 0L), ct) == 1;

    /// <summary>Drops the thread's exchange, it now shows a conversation — only while this token holds it.</summary>
    public Task DeleteAsync(string platform, string threadId, string token, CancellationToken ct) =>
        Rows(platform, threadId).Where(r => r.ClaimToken == token).ExecuteDeleteAsync(ct);

    /// <summary>
    /// 2026-12-07-dce3d: deletes the exchanges idle since before <paramref name="cutoff"/>, each only while no turn holds
    /// its thread; the count removed. The idle time is compared client-side: SQLite cannot compare a DateTimeOffset in SQL.
    /// </summary>
    public async Task<int> RemoveIdleAsync(DateTimeOffset cutoff, long nowTicks, CancellationToken ct)
    {
        var idle = (await unitOfWork.Set<FrontDeskThread>()
                .Select(r => new { r.Platform, r.ThreadId, r.LastActivityAt, r.ClaimedUntilTicks }).ToListAsync(ct))
            .Where(r => r.LastActivityAt < cutoff && r.ClaimedUntilTicks < nowTicks);
        var removed = 0;
        foreach (var row in idle)
            removed += await Rows(row.Platform, row.ThreadId).Where(r => r.ClaimedUntilTicks < nowTicks).ExecuteDeleteAsync(ct);
        return removed;
    }

    private IQueryable<FrontDeskThread> Rows(string platform, string threadId)
    {
        var key = platform.ToLowerInvariant();
        return unitOfWork.Set<FrontDeskThread>().Where(r => r.Platform == key && r.ThreadId == threadId);
    }
}
