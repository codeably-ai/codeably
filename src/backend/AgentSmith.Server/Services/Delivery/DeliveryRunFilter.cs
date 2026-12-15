using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the derived filters, applied to the runs read — an outcome selection keeps the attempts of those
/// outcomes and leaves the contributing runs out (they have none); a started-by selection keeps the runs those starters
/// started, compared as the chip counts group them. The rows are then composed from what is left, so a chip's
/// count is the runs it shows.
/// </summary>
public sealed class DeliveryRunFilter
{
    public DeliveryRunSet Apply(DeliveryRunSet runs, DeliveryFilter filter)
    {
        var outcomes = filter.Outcomes.ToHashSet(StringComparer.Ordinal);
        var starters = filter.StartedBy.ToHashSet(ConfigNames.Comparer);
        bool Started(string by) => starters.Count == 0 || starters.Contains(by);
        return runs with
        {
            Attempts = [.. runs.Attempts.Where(a => (outcomes.Count == 0 || outcomes.Contains(a.Outcome)) && Started(a.StartedBy))],
            Contributions = outcomes.Count > 0 ? [] : [.. runs.Contributions.Where(c => Started(c.StartedBy))],
        };
    }
}
