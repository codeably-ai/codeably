using AgentSmith.Contracts.Series;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-20-7534h: the review mark on the ticket's TicketSeries row — the row is created when the ticket has none
/// yet (a ticket filed a moment ago), each call in a scope of its own.</summary>
public sealed class DbTicketReviewMarks(IServiceScopeFactory scopes) : ITicketReviewMarks
{
    public async Task<bool> IsMarkedAsync(string project, string ticketKey, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<TicketSeries>().AsNoTracking()
            .AnyAsync(t => t.Project == project && t.TicketKey == ticketKey && t.HumanReview, ct);
    }

    public async Task MarkAsync(string project, string ticketKey, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
        var row = await uow.Set<TicketSeries>().FirstOrDefaultAsync(t => t.Project == project && t.TicketKey == ticketKey, ct);
        if (row is null) uow.Add(new TicketSeries { Project = project, TicketKey = ticketKey, HumanReview = true });
        else row.HumanReview = true;
        await uow.SaveChangesAsync(ct);
    }
}
