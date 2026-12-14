using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cb: the sketch share rows — added, found by an unrevoked token, listed unrevoked by conversation, and
/// revoked within their own conversation only, so a share id of another conversation changes nothing.
/// </summary>
public sealed class SketchShareRepository(IUnitOfWork unitOfWork)
{
    public async Task AddAsync(SketchShare row, CancellationToken ct)
    {
        unitOfWork.Add(row);
        await unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>The unrevoked share behind a token; null for an unknown or revoked one.</summary>
    public Task<SketchShare?> FindActiveByTokenAsync(string token, CancellationToken ct) =>
        unitOfWork.Set<SketchShare>().AsNoTracking().FirstOrDefaultAsync(e => e.Token == token && e.RevokedAt == null, ct);

    /// <summary>The unrevoked shares of these conversations, oldest first.</summary>
    public async Task<IReadOnlyList<SketchShare>> ActiveOfAsync(IReadOnlyCollection<string> sessionIds, CancellationToken ct)
    {
        var ids = sessionIds.ToList();
        return await unitOfWork.Set<SketchShare>().AsNoTracking()
            .Where(e => ids.Contains(e.SessionId) && e.RevokedAt == null).OrderBy(e => e.Id).ToListAsync(ct);
    }

    /// <summary>Revokes a share of this conversation; false when the conversation holds no share by that id.</summary>
    public async Task<bool> RevokeAsync(string sessionId, long shareId, string by, DateTimeOffset at, CancellationToken ct)
    {
        var row = await unitOfWork.Set<SketchShare>().FirstOrDefaultAsync(e => e.Id == shareId && e.SessionId == sessionId, ct);
        if (row is null) return false;
        if (row.RevokedAt is null) (row.RevokedAt, row.RevokedBy) = (at, by);
        await unitOfWork.SaveChangesAsync(ct);
        return true;
    }
}
