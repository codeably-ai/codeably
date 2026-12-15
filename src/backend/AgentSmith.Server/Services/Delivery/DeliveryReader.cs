using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-10-25-0099b: GET /api/delivery's answer. The attempts of the previous and the current period are read once,
/// filtered to the caller's projects in the query and bounded by a ceiling; their specs and changed repositories are
/// read for the attempts kept. The ticket list's own scoped read gives each ticket's bucket and its pull-request
/// records, so a row never disagrees with the Tickets page. Every span is then counted in memory.
/// <para>2026-10-26-7000c: the window's spec derivations are read once beside them and counted in cost and agent
/// time, never as attempts.</para>
/// <para>2026-12-14-666cf: the caller's PoCs' runs too (<see cref="DeliveryPocLinks"/>); kind, project and search narrow
/// what is read, outcome and started-by filter what was read (<see cref="DeliveryRunFilter"/>); the chips are counted
/// apart over the whole current span (<see cref="DeliveryFacetReader"/>), and the span's time split is summed.</para>
/// </summary>
internal sealed class DeliveryReader(
    DeliveryPocLinks pocLinks,
    DeliveryRunSource source,
    DeliveryRunFilter runFilter,
    DeliveryFacetReader facets,
    TicketListReader ticketList,
    DeliveryTicketComposer composer,
    DeliveryFiguresCalculator figures,
    DeliveryProjectRows projects,
    DeliveryEndCauseCounter causes,
    DeliveryTicketViews views,
    TimeProvider clock)
{
    /// <summary>The runs one read takes at most, per kind; the answer says when it bit.</summary>
    public const int Ceiling = 5000;

    public async Task<DeliveryView> ReadAsync(DeliveryQuery query, CancellationToken ct)
    {
        var pocs = query.ReadsPocs ? await pocLinks.ReadAsync(query.User, ct) : DeliveryPocMap.Empty;
        var read = await source.ReadAsync(query, pocs, ct);
        var runs = runFilter.Apply(read, query.Filter);
        var list = await ticketList.AllAsync(query.Scope, ct);
        IReadOnlyList<DeliveryTicket> In(DeliverySpan span) => composer.Compose(runs.Attempts, runs.Contributions, span, list.PrRecords);
        var (window, current) = (query.Window, In(query.Window.Current));
        var buckets = list.Runs.ToDictionary(t => (t.Summary.Project, t.Summary.TicketId), t => t.Summary.Bucket);
        return new DeliveryView(
            window.Period, window.Current.Start, window.Current.End, query.Chips,
            figures.Of(current), figures.Of(In(window.Previous)), [.. window.Slots.Select(s => figures.Of(In(s)))],
            causes.Of(current), projects.Of(current), views.Of(current, buckets, clock.GetUtcNow()), read.Truncated,
            query.Filter, await facets.ReadAsync(query, pocs, ct),
            current.Select(t => t.Split).Aggregate(DeliveryTimeSplitView.Zero, (sum, part) => sum.Plus(part)));
    }
}
