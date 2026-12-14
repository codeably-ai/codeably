namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-14-666cf: the filter chips with their counts — each dimension counted with the other dimensions' selections
/// (faceted), over the whole current span, so a count stays whole when the row read is truncated. Projects leave the
/// PoC projects out: a PoC is reached through Kind = poc.
/// </summary>
public sealed record DeliveryFacetsView(
    IReadOnlyList<DeliveryChipView> Kinds,
    IReadOnlyList<DeliveryChipView> Outcomes,
    IReadOnlyList<DeliveryChipView> Projects,
    IReadOnlyList<DeliveryChipView> StartedBy);
