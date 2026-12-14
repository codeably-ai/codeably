namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-10-25-0099b: GET /api/delivery — a period of ticket work in the caller's projects.
/// </summary>
/// <param name="Projects">The projects the caller may read, for the filter chips.</param>
/// <param name="Slots">The figures per slot of the period, oldest first.</param>
/// <param name="Period">day, week or month; 2026-12-14-666cf: range for a from/to range.</param>
/// <param name="Filter">2026-12-14-666cf: the filter applied.</param>
/// <param name="Facets">2026-12-14-666cf: the filter chips with their counts.</param>
/// <param name="Time">2026-12-14-666cf: where the current span's time went, over every run counted.</param>
/// <param name="Truncated">A read hit its ceiling; the oldest attempts or spec derivations, the previous period's first, are missing.</param>
public sealed record DeliveryView(
    string Period,
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<string> Projects,
    DeliveryFigures Current,
    DeliveryFigures Previous,
    IReadOnlyList<DeliveryFigures> Slots,
    IReadOnlyList<DeliveryEndCauseView> EndCauses,
    IReadOnlyList<DeliveryProjectView> ByProject,
    IReadOnlyList<DeliveryTicketView> Tickets,
    bool Truncated,
    DeliveryFilter Filter,
    DeliveryFacetsView Facets,
    DeliveryTimeSplitView Time);
