using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Series;
using AgentSmith.Contracts.Specs;

namespace AgentSmith.Application.Services.Series;

/// <summary>
/// 2026-12-20-7534h: a ticket whose fix an investigation proposed waits for a person. The mark is kept on the ticket
/// (TicketSeries.HumanReview); a series under review none that holds it, or opens or joins over it later, reviews each pull
/// request instead. End and each are left as they are: a person reviews there already.
/// </summary>
public sealed class TicketReviewMark(ITicketReviewMarks marks, ISeriesRunStore store)
{
    public Task<bool> IsMarkedAsync(ResolvedProject project, string ticketId, CancellationToken ct) =>
        marks.IsMarkedAsync(Required(project).Name, KeyOf(project, ticketId), ct);

    /// <summary>Marks the ticket and raises every active series holding it from none to each.</summary>
    public async Task MarkAsync(ResolvedProject project, string ticketId, CancellationToken ct)
    {
        await marks.MarkAsync(Required(project).Name, KeyOf(project, ticketId), ct);
        foreach (var series in (await store.ListAsync([project.Name], ct))
                     .Where(r => r.IsActive && r.Review == ReviewMode.None && r.Tickets.Any(t => t.TicketId == ticketId)))
            await store.UpdateAsync(series.Id, Raised, ct);
    }

    /// <summary>Raises the series from none to each when one of the tickets is marked.</summary>
    public async Task RaiseIfMarkedAsync(ResolvedProject project, string seriesId, IEnumerable<SeriesTicket> tickets, CancellationToken ct)
    {
        foreach (var ticket in tickets)
            if (await IsMarkedAsync(project, ticket.TicketId, ct))
            {
                await store.UpdateAsync(seriesId, Raised, ct);
                return;
            }
    }

    /// <summary>A review under a marked ticket: none becomes each, end and each stay.</summary>
    public static ReviewMode Raise(ReviewMode review, bool marked) => marked && review == ReviewMode.None ? ReviewMode.Each : review;

    public static SeriesRunRecord Raised(SeriesRunRecord record) =>
        record.Review == ReviewMode.None ? record with { Review = ReviewMode.Each } : record;

    public static string KeyOf(ResolvedProject project, string ticketId) =>
        TicketKey.For(Required(project).Tracker.Type.ToString().ToLowerInvariant(), ticketId).Value;

    private static ResolvedProject Required(ResolvedProject project) => project ?? throw new ArgumentNullException(nameof(project));
}
