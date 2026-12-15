using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the chips, counted faceted — each dimension's chips count the runs that pass every OTHER
/// dimension's selection, so choosing an outcome narrows the kind counts but not the other outcomes'. Every kind is a
/// chip; every project chip offered is one; an outcome or a starter is one when it counts runs or is selected.
/// </summary>
public sealed class DeliveryFacetCounter
{
    private enum Dimension { Kind, Outcome, Project, Starter }

    public DeliveryFacetsView Of(IReadOnlyList<DeliveryFacetEntry> entries, DeliveryFilter filter, IReadOnlyList<string> projects)
    {
        Dictionary<string, int> Count(Dimension d, Func<DeliveryFacetEntry, string?> value) =>
            entries.Where(e => PassesAllBut(e, filter, d) && value(e) is not null)
                .GroupBy(e => value(e)!, ConfigNames.Comparer)
                .ToDictionary(g => g.Key, g => g.Sum(e => e.Count), ConfigNames.Comparer);
        var outcomes = Count(Dimension.Outcome, e => e.Outcome);
        var starters = Count(Dimension.Starter, e => e.Starter);
        return new DeliveryFacetsView(
            Chips(DeliveryKinds.All, Count(Dimension.Kind, e => e.Kind)),
            Chips(DeliveryOutcomes.All.Where(o => outcomes.ContainsKey(o) || filter.Outcomes.Contains(o)), outcomes),
            Chips(projects, Count(Dimension.Project, e => e.Project)),
            Chips(starters.OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal).Select(s => s.Key)
                .Concat(filter.StartedBy.Where(s => !starters.ContainsKey(s))), starters));
    }

    private static IReadOnlyList<DeliveryChipView> Chips(IEnumerable<string> values, Dictionary<string, int> counts) =>
        [.. values.Select(v => new DeliveryChipView(v, counts.GetValueOrDefault(v)))];

    private static bool PassesAllBut(DeliveryFacetEntry e, DeliveryFilter filter, Dimension skip) =>
        (skip == Dimension.Kind || Holds(filter.Kinds, e.Kind))
        && (skip == Dimension.Outcome || Holds(filter.Outcomes, e.Outcome))
        && (skip == Dimension.Project || Holds(filter.Projects, e.Project, ConfigNames.Comparer))
        && (skip == Dimension.Starter || Holds(filter.StartedBy, e.Starter));

    private static bool Holds(IReadOnlyList<string> selected, string? value, IEqualityComparer<string>? comparer = null) =>
        selected.Count == 0 || (value is not null && selected.Contains(value, comparer ?? StringComparer.Ordinal));
}
