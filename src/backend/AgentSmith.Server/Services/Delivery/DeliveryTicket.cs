using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-10-25-0099b: one ticket's attempts in a span, oldest first, and the merge that followed its first one
/// inside the span; null when none did.
/// <para>2026-12-14-666cf: or one PoC's ('poc:&lt;id&gt;'), merged meaning deployed; and its contributing runs, oldest
/// first. A row may hold contributing runs only (a ticket whose spec was derived, a PoC being built): it has no
/// attempt, so it is no ticket worked and cannot merge.</para>
/// </summary>
public sealed record DeliveryTicket(
    string Project,
    string TicketId,
    IReadOnlyList<DeliveryAttempt> Attempts,
    DateTimeOffset? MergedAt,
    IReadOnlyList<DeliveryContribution>? Contributing = null)
{
    public DeliveryAttempt First => Attempts[0];

    public DeliveryAttempt Newest => Attempts[^1];

    public IReadOnlyList<DeliveryContribution> Contributions => Contributing ?? [];

    public bool IsWorked => Attempts.Count > 0;

    /// <summary>Its attempts' kind; for a row of contributing runs only, theirs.</summary>
    public string Kind => IsWorked ? First.Kind : Contributions.Count > 0 ? Contributions[0].Kind : DeliveryKinds.Code;

    /// <summary>When its first run in the span started.</summary>
    public DateTimeOffset StartedAt =>
        Attempts.Select(a => a.Row.StartedAt).Concat(Contributions.Select(c => c.StartedAt)).Min();

    public decimal CostUsd => Attempts.Sum(a => a.Row.CostUsd) + Contributions.Sum(c => c.CostUsd);

    public double AgentSeconds => Attempts.Sum(a => a.Seconds) + Contributions.Sum(c => c.Seconds);

    public DeliveryTimeSplitView Split => Attempts.Select(a => a.TimeSplit).Concat(Contributions.Select(c => c.TimeSplit))
        .Aggregate(DeliveryTimeSplitView.Zero, (sum, part) => sum.Plus(part));
}
