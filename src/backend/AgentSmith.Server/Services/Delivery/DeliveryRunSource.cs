using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the window's runs, read once for the previous and the current span — the code attempts with what
/// they worked on, the spec derivations, and the runs of the caller's PoCs — each read only when its kind is wanted,
/// with the search and before its ceiling; then classified (<see cref="DeliveryRunClassifier"/>).
/// </summary>
public sealed class DeliveryRunSource(
    DeliveryAttemptRepository rows, DeliveryWorkRepository work, DeliveryRunClassifier classifier)
{
    private static readonly DeliveryAttemptRead None = new([], false);

    public async Task<DeliveryRunSet> ReadAsync(DeliveryQuery query, DeliveryPocMap pocs, CancellationToken ct)
    {
        var (from, to, q, filter) = (query.Window.Previous.FromKey, query.Window.Current.ToKey, query.Filter.Q, query.Filter);
        var code = filter.Wants(DeliveryKinds.Code) ? await rows.ReadAsync(query.Scope, from, to, q, DeliveryReader.Ceiling, ct) : None;
        var specs = filter.Wants(DeliveryKinds.Spec) ? await rows.DerivationsAsync(query.Scope, from, to, q, DeliveryReader.Ceiling, ct) : None;
        var poc = filter.Wants(DeliveryKinds.Poc) && query.ReadsPocs
            ? await rows.PocRunsAsync(pocs.RunIdsIn(from, to), from, to, q, pocs.PassingRunIds(q), DeliveryReader.Ceiling, ct)
            : None;
        var (specRows, repoRows) = await WorkAsync(query, code, from, to, ct);
        var set = await classifier.ClassifyAsync(code.Rows, specs.Rows, poc.Rows, pocs, specRows, repoRows, ct);
        return set with { Truncated = code.Truncated || specs.Truncated || poc.Truncated };
    }

    private async Task<(IReadOnlyList<DeliverySpecRow>, IReadOnlyList<DeliveryRepoRow>)> WorkAsync(
        DeliveryQuery query, DeliveryAttemptRead code, string from, string to, CancellationToken ct)
    {
        if (code.Rows.Count == 0) return ([], []);
        // The ceiling drops the oldest attempts; the children are read for the attempts kept.
        var floor = code.Truncated ? code.Rows[^1].RunId : from;
        return (await work.SpecsAsync(query.Scope, floor, to, ct), await work.ReposAsync(query.Scope, floor, to, ct));
    }
}
