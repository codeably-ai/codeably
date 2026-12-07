using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// Data access for chat-run bindings over a scoped unit of work. The bind, question and close
/// writes are conditional — an insert the unique run id refuses a second time, single UPDATE
/// statements with the expected state in the WHERE clause: every replica follows the open
/// bindings, and a read-then-write would let two of them post the same question or outcome.
/// </summary>
public sealed class ChatRunBindingRepository(
    IUnitOfWork unitOfWork, TimeProvider timeProvider, IUniqueViolationTranslator violations)
{
    /// <summary>2026-12-06-d153e: insert if absent; a unique-key race lost to another replica counts as bound.</summary>
    public async Task<bool> TryBindAsync(ChatRunBindingFact fact, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(fact);
        if (await unitOfWork.Set<ChatRunBinding>().AnyAsync(b => b.RunId == fact.RunId, ct)) return false;
        var entry = unitOfWork.Add(new ChatRunBinding
        {
            RunId = fact.RunId, Platform = fact.Platform, ChannelId = fact.ChannelId,
            ThreadId = fact.ThreadId, RequestedBy = fact.RequestedBy, ReplyEndpoint = fact.ReplyEndpoint,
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

    public async Task<IReadOnlyList<ChatRunBindingFact>> ListOpenAsync(CancellationToken ct) =>
        await Open().OrderBy(b => b.Id).Select(b => ToFact(b)).ToListAsync(ct);

    /// <summary>2026-12-06-d153e: one read over every followed ticket. SQLite cannot compare DateTimeOffset in SQL, so the
    /// start time is returned for the caller to compare.</summary>
    public async Task<IReadOnlyList<ChatRunCandidate>> ListUnboundRunsAsync(
        IReadOnlyCollection<string> projects, IReadOnlyCollection<string> ticketIds, CancellationToken ct)
    {
        if (projects.Count == 0 || ticketIds.Count == 0) return [];
        var bound = unitOfWork.Set<ChatRunBinding>().Select(b => b.RunId);
        return await unitOfWork.Set<Run>().AsNoTracking()
            .Where(r => projects.Contains(r.Project) && ticketIds.Contains(r.TicketId)
                && !bound.Contains(r.Id))
            .OrderBy(r => r.Id)
            .Select(r => new ChatRunCandidate(r.Id, r.Project, r.TicketId, r.StartedAt))
            .ToListAsync(ct);
    }

    public async Task<bool> TryRecordQuestionAsync(
        string runId, string questionId, string? answerableJson, CancellationToken ct) =>
        await Unrecorded(runId, questionId, answerableJson is not null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.QuestionId, questionId)
                .SetProperty(b => b.QuestionJson, answerableJson)
                .SetProperty(b => b.UpdatedAt, timeProvider.GetUtcNow()), ct) > 0;

    public async Task<bool> TryCloseAsync(string runId, CancellationToken ct)
    {
        var now = timeProvider.GetUtcNow();
        return await Open().Where(b => b.RunId == runId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(b => b.ClosedAt, now)
                .SetProperty(b => b.UpdatedAt, now), ct) > 0;
    }

    // A new question, or — with its buttons — the same one posted before as information only.
    private IQueryable<ChatRunBinding> Unrecorded(string runId, string questionId, bool answerable)
    {
        var open = Open().Where(b => b.RunId == runId);
        return answerable
            ? open.Where(b => b.QuestionId == null || b.QuestionId != questionId || b.QuestionJson == null)
            : open.Where(b => b.QuestionId == null || b.QuestionId != questionId);
    }

    private IQueryable<ChatRunBinding> Open() =>
        unitOfWork.Set<ChatRunBinding>().Where(b => b.ClosedAt == null);

    private static ChatRunBindingFact ToFact(ChatRunBinding b) =>
        new(
            b.RunId, b.Platform, b.ChannelId, b.ThreadId, b.RequestedBy, b.ReplyEndpoint,
            b.CreatedAt, b.QuestionId, b.QuestionJson);
}
