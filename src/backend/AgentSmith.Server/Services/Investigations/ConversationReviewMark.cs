using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.Investigations;

/// <summary>
/// 2026-12-20-7534h: the HumanReview mark of a conversation an investigation's finding came back to. Filing its proposal
/// marks the filed tickets (the filing run's SeriesMembership) and clears it here; a steward's series edit in it marks the
/// ticket. Each write in a scope of its own, apart from the turn's unit of work.
/// </summary>
public sealed class ConversationReviewMark(IServiceScopeFactory scopes)
{
    public async Task<bool> IsMarkedAsync(string conversation, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await Sessions(scope, conversation).AsNoTracking().AnyAsync(s => s.HumanReview, ct);
    }

    /// <summary>2026-12-20-7534i: marks the conversation — a deploy watch's fix draft waits for a person as an investigation's does.
    /// </summary>
    public async Task MarkAsync(string conversation, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await Sessions(scope, conversation).ExecuteUpdateAsync(r => r.SetProperty(s => s.HumanReview, true), ct);
    }

    public async Task ClearAsync(string conversation, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await Sessions(scope, conversation).Where(s => s.HumanReview)
            .ExecuteUpdateAsync(r => r.SetProperty(s => s.HumanReview, false), ct);
    }

    /// <summary>A steward's edit of the ticket's series in a marked conversation marks the ticket.</summary>
    public async Task MarkTicketIfMarkedAsync(ResolvedProject project, string ticketId, string conversation, CancellationToken ct)
    {
        if (!await IsMarkedAsync(conversation, ct)) return;
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<Application.Services.Series.TicketReviewMark>().MarkAsync(project, ticketId, ct);
    }

    private static IQueryable<SpecDialogSession> Sessions(AsyncServiceScope scope, string conversation) =>
        scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<SpecDialogSession>().Where(s => s.SessionId == conversation);
}
