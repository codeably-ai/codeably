namespace AgentSmith.Contracts.Series;

/// <summary>2026-12-20-7534h: a ticket whose fix came out of an investigation waits for a person (TicketSeries.HumanReview) —
/// a series over it under review none reviews each pull request instead.</summary>
public interface ITicketReviewMarks
{
    Task<bool> IsMarkedAsync(string project, string ticketKey, CancellationToken ct);

    Task MarkAsync(string project, string ticketKey, CancellationToken ct);
}
