using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-07-77d3f: the conversations of PoCs — the one a PoC has, binding a shaped PoC to the conversation that shaped
/// it, and closing them when the PoC goes. The writer claim is <see cref="PocChatClaimRepository"/>.
/// </summary>
public sealed class PocChatSessionRepository(IUnitOfWork unitOfWork)
{
    /// <summary>The open conversation of <paramref name="pocId"/>, newest first; null when it has none open.</summary>
    public Task<SpecDialogSession?> OpenOfPocAsync(long pocId, CancellationToken ct) =>
        unitOfWork.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.PocId == pocId && s.IsOpen).OrderByDescending(s => s.Id).FirstOrDefaultAsync(ct);

    /// <summary>2026-12-10-8f86: <paramref name="userId"/>'s open PoC conversations on <paramref name="platform"/> that have
    /// shaped no PoC yet, newest first — another person's are never loaded.</summary>
    public async Task<IReadOnlyList<SpecDialogSession>> OpenUnshapedOfAsync(string platform, string userId, CancellationToken ct) =>
        await unitOfWork.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.Platform == platform && s.UserId == userId && s.Origin == SpecDialogOrigin.Poc && s.PocId == null && s.IsOpen)
            .OrderByDescending(s => s.Id).ToListAsync(ct);

    /// <summary>Binds the PoC chat <paramref name="sessionId"/> to the PoC it shaped; false when it is bound already.</summary>
    public async Task<bool> BindAsync(string sessionId, long pocId, CancellationToken ct) =>
        await unitOfWork.Set<SpecDialogSession>()
            .Where(s => s.SessionId == sessionId && s.PocId == null && s.Origin == SpecDialogOrigin.Poc)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.PocId, pocId), ct) > 0;

    /// <summary>The PoC <paramref name="sessionId"/> is bound to, or null.</summary>
    public Task<long?> PocOfAsync(string sessionId, CancellationToken ct) =>
        unitOfWork.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.SessionId == sessionId).Select(s => s.PocId).FirstOrDefaultAsync(ct);

    /// <summary>The session ids of every conversation of <paramref name="pocId"/>, open or closed.</summary>
    public async Task<IReadOnlyList<string>> SessionsOfAsync(long pocId, CancellationToken ct) =>
        await unitOfWork.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.PocId == pocId).Select(s => s.SessionId).ToListAsync(ct);

    /// <summary>Closes every conversation of <paramref name="pocId"/>; the transcripts stay.</summary>
    public Task<int> CloseOfPocAsync(long pocId, CancellationToken ct) =>
        unitOfWork.Set<SpecDialogSession>().Where(s => s.PocId == pocId && s.IsOpen)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.IsOpen, false), ct);

    /// <summary>2026-12-14-666cm: closes <paramref name="sessionId"/> only while it is an open PoC chat that has shaped no PoC;
    /// false when it is not one (any more).</summary>
    public async Task<bool> CloseUnshapedAsync(string sessionId, CancellationToken ct) =>
        await unitOfWork.Set<SpecDialogSession>()
            .Where(s => s.SessionId == sessionId && s.Origin == SpecDialogOrigin.Poc && s.PocId == null && s.IsOpen)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.IsOpen, false), ct) > 0;

    /// <summary>2026-12-14-666cm: deletes every uploaded file (images and file sets) of <paramref name="sessionIds"/>; the
    /// number of files deleted.</summary>
    public async Task<int> DeleteUploadsAsync(IReadOnlyCollection<string> sessionIds, CancellationToken ct) =>
        sessionIds.Count == 0
            ? 0
            : await unitOfWork.Set<ReferenceFile>().Where(f => sessionIds.Contains(f.SessionId)).ExecuteDeleteAsync(ct);

    /// <summary>Of <paramref name="sessionIds"/>, the ones bound to a PoC whose preview was active at or after
    /// <paramref name="sinceTicks"/> — the conversations whose build sandbox the reapers spare.</summary>
    public async Task<IReadOnlyList<string>> PreviewActiveAsync(
        IReadOnlyCollection<string> sessionIds, long sinceTicks, CancellationToken ct) =>
        sessionIds.Count == 0
            ? []
            : await (from s in unitOfWork.Set<SpecDialogSession>().AsNoTracking()
                     join p in unitOfWork.Set<Poc>().AsNoTracking() on s.PocId equals p.Id
                     where sessionIds.Contains(s.SessionId) && p.PreviewActiveAtTicks >= sinceTicks
                     select s.SessionId).ToListAsync(ct);
}
