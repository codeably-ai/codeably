using AgentSmith.Server.Extensions;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-10-25-0099b: the key figures of a span's tickets. Merge rate and cost per merged share one denominator —
/// the tickets worked in the span, of which some merged by its end; time to merge runs from the first attempt's
/// start to the merge. Nothing over zero is a number: those figures are null.
/// <para>2026-10-26-7000c: the span's spec derivations add to Spend, so to cost per merged, and to agent seconds;
/// every count and rate is the attempts' alone.</para>
/// <para>2026-12-14-666cf: so do the PoC build turns — every contributing run rides on its row; a row of contributing
/// runs only is no ticket worked. A PoC row counts as merged once deployed.</para>
/// </summary>
public sealed class DeliveryFiguresCalculator
{
    public DeliveryFigures Of(IReadOnlyList<DeliveryTicket> rows)
    {
        var worked = rows.Where(t => t.IsWorked).ToList();
        var attempts = worked.SelectMany(t => t.Attempts).ToList();
        var merged = worked.Where(t => t.MergedAt is not null).ToList();
        var spend = rows.Sum(t => t.CostUsd);
        return new DeliveryFigures(
            worked.Count, attempts.Count, merged.Count,
            Ratio(merged.Count, worked.Count),
            merged.Select(t => (t.MergedAt!.Value - t.First.Row.StartedAt).TotalSeconds).MedianOrNull(),
            Ratio(attempts.Count(a => a.Rework), worked.Count),
            spend,
            merged.Count == 0 ? null : spend / merged.Count,
            rows.Sum(t => t.AgentSeconds));
    }

    private static double? Ratio(int part, int whole) => whole == 0 ? null : (double)part / whole;
}
