using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>2026-12-14-666cf: the time split of every run the page kept, read in two queries over their ids.</summary>
public sealed class DeliveryTimeSplits(DeliveryTimeRepository times, DeliveryTimeSplitter splitter, TimeProvider clock)
{
    public async Task<IReadOnlyDictionary<string, DeliveryTimeSplitView>> ForAsync(
        IReadOnlyList<(DeliveryAttemptRow Row, double Seconds)> runs, CancellationToken ct)
    {
        var ids = runs.Select(r => r.Row.RunId).ToList();
        var steps = (await times.StepSumsAsync(ids, ct)).ToLookup(s => s.RunId, StringComparer.Ordinal);
        var segments = (await times.SegmentsAsync(ids, ct)).ToLookup(s => s.RunId, StringComparer.Ordinal);
        var now = clock.GetUtcNow();
        return runs.DistinctBy(r => r.Row.RunId).ToDictionary(
            r => r.Row.RunId, r => splitter.Of(r.Row, r.Seconds, [.. steps[r.Row.RunId]], [.. segments[r.Row.RunId]], now),
            StringComparer.Ordinal);
    }
}
