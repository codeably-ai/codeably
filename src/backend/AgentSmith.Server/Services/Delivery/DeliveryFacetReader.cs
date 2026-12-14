using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the chips' counts over the current span — the grouped count of the ticket runs in the caller's
/// projects and the caller's PoC runs, both searched and neither bounded by the ceiling, classified by the rules the
/// rows use and counted faceted (<see cref="DeliveryFacetCounter"/>).
/// </summary>
public sealed class DeliveryFacetReader(
    DeliveryFacetRepository facets, DeliveryAttemptOutcome outcomes, DeliveryStartedBy starters, DeliveryFacetCounter counter)
{
    public async Task<DeliveryFacetsView> ReadAsync(DeliveryQuery query, DeliveryPocMap pocs, CancellationToken ct)
    {
        var (from, to, q) = (query.Window.Current.FromKey, query.Window.Current.ToKey, query.Filter.Q);
        var tickets = await facets.TicketRunsAsync(query.CallerScope, from, to, q, ct);
        var poc = query.ReadsPocs
            ? await facets.PocRunsAsync(pocs.RunIdsIn(from, to), from, to, q, pocs.PassingRunIds(q), ct)
            : [];
        IReadOnlyList<DeliveryFacetEntry> entries =
        [
            .. tickets.Select(r => Entry(r, r.Project, null)),
            .. poc.Select(r => Entry(r, null, pocs.Runs.GetValueOrDefault(r.RunId!)?.Person)),
        ];
        return counter.Of(entries, query.Filter, query.Chips);
    }

    private DeliveryFacetEntry Entry(DeliveryFacetRow row, string? project, string? person) => new(
        DeliveryKinds.ByPipeline.GetValueOrDefault(row.Pipeline, DeliveryKinds.Code), project,
        DeliveryKinds.AttemptPipelines.Contains(row.Pipeline) ? outcomes.Classify(row.Status, row.EndKind, row.IsFinished) : null,
        starters.OfColumns(person, row.Starter), row.Count);
}
