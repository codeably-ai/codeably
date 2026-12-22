using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-21-09b1b: mailbox access requests over a scoped unit of work — one open per connection (lower-cased) and
/// requester, checked before the insert as PocAccessRequests are; a state that leaves open once. Review fix 2026-12-21: a
/// concurrent filing that passed the same check meets the unique open index and is answered as already open.
/// </summary>
public sealed class ConnectionAccessRequestRepository(IUnitOfWork unitOfWork, IUniqueViolationTranslator violations)
{
    /// <summary>Stores an open request; false when this person already has one open for the connection.</summary>
    public async Task<bool> AddOpenAsync(ConnectionAccessRequest row, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        row.Connection = row.Connection.Trim().ToLowerInvariant();
        if (await Rows().AnyAsync(r => r.Connection == row.Connection && r.Principal == row.Principal && r.State == ConnectionAccessRequestStates.Open, ct))
            return false;
        row.State = ConnectionAccessRequestStates.Open;
        var added = unitOfWork.Add(row);
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (violations.IsUniqueViolation(ex))
        {
            added.State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>Every request, open ones first, newest first within each.</summary>
    public async Task<IReadOnlyList<ConnectionAccessRequest>> AllAsync(CancellationToken ct) =>
        await Rows().OrderBy(r => r.State == ConnectionAccessRequestStates.Open ? 0 : 1).ThenByDescending(r => r.Id).ToListAsync(ct);

    /// <summary>The requester's own requests, newest first.</summary>
    public async Task<IReadOnlyList<ConnectionAccessRequest>> OfAsync(string principal, CancellationToken ct) =>
        await Rows().Where(r => r.Principal == principal).OrderByDescending(r => r.Id).ToListAsync(ct);

    public Task<int> OpenCountAsync(CancellationToken ct) => Rows().CountAsync(r => r.State == ConnectionAccessRequestStates.Open, ct);

    /// <summary>Answers an open request as done or declined; false when it is not there or no longer open.</summary>
    public async Task<bool> AnswerAsync(long id, string state, string? note, string by, long atTicks, CancellationToken ct) =>
        await unitOfWork.Set<ConnectionAccessRequest>().Where(r => r.Id == id && r.State == ConnectionAccessRequestStates.Open)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.State, state).SetProperty(r => r.Note, note)
                .SetProperty(r => r.AnsweredBy, by).SetProperty(r => r.AnsweredAtTicks, atTicks), ct) == 1;

    private IQueryable<ConnectionAccessRequest> Rows() => unitOfWork.Set<ConnectionAccessRequest>().AsNoTracking();
}
