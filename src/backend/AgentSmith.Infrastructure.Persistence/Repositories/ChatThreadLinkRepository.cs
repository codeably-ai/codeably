using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-06-d153b: the chat threads linked to Work it out conversations, over a scoped unit of work. Every write is
/// one conditional statement, so two replicas binding a session or taking a card cannot both win.
/// </summary>
public sealed class ChatThreadLinkRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    public Task<ChatThreadLink?> FindByThreadAsync(string platform, string threadId, CancellationToken ct)
    {
        var key = platform.ToLowerInvariant();
        return Rows.AsNoTracking().FirstOrDefaultAsync(r => r.Platform == key && r.ThreadId == threadId, ct);
    }

    public Task<ChatThreadLink?> FindBySessionAsync(string sessionId, CancellationToken ct) =>
        Rows.AsNoTracking().Where(r => r.SessionId == sessionId).OrderBy(r => r.Id).FirstOrDefaultAsync(ct);

    /// <summary>The link written for this dialog id whose conversation has not been found yet.</summary>
    public Task<ChatThreadLink?> FindUnboundByDialogAsync(string dialogId, CancellationToken ct) =>
        Rows.AsNoTracking().Where(r => r.DialogId == dialogId && r.SessionId == null).OrderBy(r => r.Id).FirstOrDefaultAsync(ct);

    /// <summary>Stores a new link; false when the thread already has one (another message won the race).</summary>
    public async Task<bool> AddAsync(ChatThreadLink row, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        row.Platform = row.Platform.ToLowerInvariant();
        var entry = unitOfWork.Add(row);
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

    /// <summary>Binds the session to a link that has none; false when another caller bound it first.</summary>
    public async Task<bool> BindAsync(long id, string sessionId, CancellationToken ct) =>
        await Rows.Where(r => r.Id == id && r.SessionId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.SessionId, sessionId), ct) == 1;

    /// <summary>Removes a link still bound to this session; false when another caller removed or rebound it first.</summary>
    public async Task<bool> RemoveAsync(long id, string sessionId, CancellationToken ct) =>
        await Rows.Where(r => r.Id == id && r.SessionId == sessionId).ExecuteDeleteAsync(ct) == 1;

    /// <summary>2026-12-06-d153d: removes a link no conversation was found under yet — its open was refused.</summary>
    public async Task<bool> RemoveUnboundAsync(long id, CancellationToken ct) =>
        await Rows.Where(r => r.Id == id && r.SessionId == null).ExecuteDeleteAsync(ct) == 1;

    /// <summary>Records the card now shown in the thread.</summary>
    public Task SetCardAsync(long id, string messageId, string proposalId, CancellationToken ct) =>
        Rows.Where(r => r.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(r => r.CardMessageId, messageId).SetProperty(r => r.CardProposalId, proposalId), ct);

    /// <summary>Forgets the card of this proposal; true for the one caller that took it, which clears its buttons.</summary>
    public async Task<bool> TakeCardAsync(long id, string proposalId, CancellationToken ct) =>
        await Rows.Where(r => r.Id == id && r.CardProposalId == proposalId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CardMessageId, (string?)null)
                .SetProperty(r => r.CardProposalId, (string?)null), ct) == 1;

    /// <summary>2026-12-06-d153e: every link whose conversation is open, with that session's project, bound ticket key and
    /// latest filing — no transcript is read, since the chat-run follower asks this on every pass.</summary>
    public async Task<IReadOnlyList<ChatThreadLinkSession>> ListOpenAsync(CancellationToken ct) =>
        await (from link in Rows.AsNoTracking()
               join session in unitOfWork.Set<SpecDialogSession>() on link.SessionId equals session.SessionId
               where session.IsOpen
               orderby link.Id
               select new ChatThreadLinkSession(link, new SpecDialogSession
               {
                   SessionId = session.SessionId, ThreadId = session.ThreadId, Project = session.Project,
                   TicketKey = session.TicketKey, LatestFilingJson = session.LatestFilingJson,
               })).ToListAsync(ct);

    private IQueryable<ChatThreadLink> Rows => unitOfWork.Set<ChatThreadLink>();
}
