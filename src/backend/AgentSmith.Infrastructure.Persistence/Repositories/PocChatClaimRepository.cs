using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3f: one writer at a time in a PoC conversation. A message claims it for its sender with ONE conditional
/// update: free, already theirs, or idle since before the cutoff with no live turn. The turn's liveness is read from the
/// run the conversation names (RunningRunId is never cleared, so its being set says nothing), judged as
/// <see cref="PocRunGateRepository.IsLiveAsync"/> judges a run; the update re-reads the holder and the claim time it was
/// judged on, so a message or a turn that came in between makes it change nothing.
/// <para>2026-12-11-470db: Work it out conversations hold the same claim, by surface (page or agent) instead of by person;
/// their holder is handed over by Take over, and read for the page and for talk.</para>
/// </summary>
public sealed class PocChatClaimRepository(IUnitOfWork unitOfWork, PocRunGateRepository runs)
{
    public async Task<PocChatClaim> ClaimAsync(PocChatClaimRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        var row = await unitOfWork.Set<SpecDialogSession>().AsNoTracking().Where(s => s.SessionId == request.SessionId)
            .Select(s => new { s.HolderId, s.HeldAtTicks, s.RunningRunId }).FirstOrDefaultAsync(ct);
        if (row is null) return PocChatClaim.Missing;
        var lapsed = row.HeldAtTicks is not { } at || at < request.CutoffTicks;
        var turnLive = row.RunningRunId is { } runId && await runs.IsLiveAsync(runId, request.StaleAfter, ct);
        var free = row.HolderId is null || row.HolderId == request.Principal || (lapsed && !turnLive);
        if (!free) return PocChatClaim.HeldBy(row.HolderId!);
        var moved = await unitOfWork.Set<SpecDialogSession>()
            .Where(s => s.SessionId == request.SessionId && s.HolderId == row.HolderId && s.HeldAtTicks == row.HeldAtTicks
                && s.RunningRunId == row.RunningRunId)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.HolderId, request.Principal)
                .SetProperty(s => s.HeldAtTicks, request.NowTicks), ct);
        return moved > 0 ? PocChatClaim.Taken : await ClaimAgainAsync(request, ct);
    }

    /// <summary>2026-12-11-470db: who holds the conversation now; null when nobody does or there is no such conversation.</summary>
    public Task<string?> HolderAsync(string sessionId, CancellationToken ct) =>
        unitOfWork.Set<SpecDialogSession>().AsNoTracking().Where(s => s.SessionId == sessionId)
            .Select(s => s.HolderId).FirstOrDefaultAsync(ct);

    /// <summary>2026-12-11-470db: the claim moves to <paramref name="holder"/> whoever held it — Take over. False when there is
    /// no such conversation.</summary>
    public async Task<bool> HandOverAsync(string sessionId, string holder, long nowTicks, CancellationToken ct) =>
        await unitOfWork.Set<SpecDialogSession>().Where(s => s.SessionId == sessionId)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.HolderId, holder).SetProperty(s => s.HeldAtTicks, nowTicks), ct) > 0;

    // Someone wrote between the read and the update: the holder as it stands now answers.
    private async Task<PocChatClaim> ClaimAgainAsync(PocChatClaimRequest request, CancellationToken ct)
    {
        var holder = await unitOfWork.Set<SpecDialogSession>().AsNoTracking().Where(s => s.SessionId == request.SessionId)
            .Select(s => s.HolderId).FirstOrDefaultAsync(ct);
        return holder == request.Principal ? PocChatClaim.Taken : PocChatClaim.HeldBy(holder ?? string.Empty);
    }
}
