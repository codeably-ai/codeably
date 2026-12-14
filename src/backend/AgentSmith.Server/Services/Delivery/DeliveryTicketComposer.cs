using AgentSmith.Contracts.Reviews;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-10-25-0099b: the tickets of one span — the attempts whose id time falls in it, grouped by (project, ticket)
/// — each with the earliest merge of its pull requests at or after its first attempt's start and by the span's end,
/// so a closed span's figures never move afterwards. The merge instant is the host's, as the PR record stores it.
/// <para>2026-12-14-666cf: the contributing runs join their row, or make one of their own; a PoC row's merge is its
/// first delivered attempt's finish by the span's end — a poc-deploy or -publish run ends success only once its rollout
/// ended deployed.</para>
/// </summary>
public sealed class DeliveryTicketComposer
{
    public IReadOnlyList<DeliveryTicket> Compose(
        IEnumerable<DeliveryAttempt> attempts, IEnumerable<DeliveryContribution> contributions, DeliverySpan span,
        ILookup<(string Project, string TicketId), PrReviewRecordView> records)
    {
        var tried = attempts.Where(a => span.Holds(a.Row.RunId)).ToLookup(a => (a.Row.Project, a.Row.TicketId));
        var added = contributions.Where(c => span.Holds(c.RunId)).ToLookup(c => (c.Project, c.TicketId));
        return [.. tried.Select(g => g.Key).Union(added.Select(g => g.Key))
            .Select(key => Ticket(key, [.. tried[key].OrderBy(a => a.Row.RunId, StringComparer.Ordinal)],
                [.. added[key].OrderBy(c => c.RunId, StringComparer.Ordinal)], span, records[key]))];
    }

    private static DeliveryTicket Ticket(
        (string Project, string TicketId) key, List<DeliveryAttempt> attempts, List<DeliveryContribution> contributions,
        DeliverySpan span, IEnumerable<PrReviewRecordView> records) =>
        new(key.Project, key.TicketId, attempts, MergedAt(attempts, span, records), contributions);

    private static DateTimeOffset? MergedAt(List<DeliveryAttempt> attempts, DeliverySpan span, IEnumerable<PrReviewRecordView> records)
    {
        if (attempts.Count == 0) return null;
        if (attempts[0].Kind == DeliveryKinds.Poc)
            return attempts.Where(a => a.Outcome == DeliveryOutcomes.Delivered && a.Row.FinishedAt is { } f && f <= span.End)
                .Select(a => a.Row.FinishedAt).Min();
        var first = attempts[0].Row.StartedAt;
        return records
            .Where(r => r.State == PrReviewStates.Merged && r.StateAt is { } at && at >= first && at <= span.End)
            .Select(r => r.StateAt)
            .Min();
    }
}
