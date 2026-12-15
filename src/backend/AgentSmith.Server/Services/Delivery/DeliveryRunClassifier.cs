using AgentSmith.Infrastructure.Persistence.Repositories;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the rows read made into attempts and contributing runs — a PoC run keyed to its PoC's row
/// ('poc:&lt;id&gt;', titled by the PoC, in its project), each with who started it and where its time went.
/// </summary>
public sealed class DeliveryRunClassifier(
    DeliveryAttemptOutcome outcomes, DeliveryStartedBy starters, DeliveryTimeSplits splits, TimeProvider clock)
{
    public async Task<DeliveryRunSet> ClassifyAsync(
        IReadOnlyList<DeliveryAttemptRow> code, IReadOnlyList<DeliveryAttemptRow> specs, IReadOnlyList<DeliveryAttemptRow> poc,
        DeliveryPocMap pocs, IReadOnlyList<DeliverySpecRow> specRows, IReadOnlyList<DeliveryRepoRow> repoRows, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var specsOf = specRows.ToLookup(s => s.RunId, StringComparer.Ordinal);
        var reposOf = repoRows.ToLookup(r => r.RunId, r => r.RepoName, StringComparer.Ordinal);
        var keyed = poc.Select(r => Keyed(r, pocs)).ToList();
        var person = keyed.ToDictionary(r => r.RunId, r => pocs.Runs[r.RunId].Person, StringComparer.Ordinal);
        var attempts = code.Concat(keyed.Where(r => DeliveryKinds.AttemptPipelines.Contains(r.Pipeline)))
            .Select(r => outcomes.Of(r, [.. specsOf[r.RunId]], [.. reposOf[r.RunId].Distinct()], now)).ToList();
        var contributions = specs.Concat(keyed.Where(r => !DeliveryKinds.AttemptPipelines.Contains(r.Pipeline)))
            .Select(r => (Row: r, Run: outcomes.Contribution(r, now))).ToList();
        var split = await splits.ForAsync(
            [.. attempts.Select(a => (a.Row, a.Seconds)), .. contributions.Select(c => (c.Row, c.Run.Seconds))], ct);
        string StartedBy(DeliveryAttemptRow r) => starters.Of(r, person.GetValueOrDefault(r.RunId));
        return new DeliveryRunSet(
            [.. attempts.Select(a => a with { StartedBy = StartedBy(a.Row), Split = split[a.Row.RunId] })],
            [.. contributions.Select(c => c.Run with { StartedBy = StartedBy(c.Row), Split = split[c.Row.RunId] })],
            false);
    }

    private static DeliveryAttemptRow Keyed(DeliveryAttemptRow row, DeliveryPocMap pocs)
    {
        var poc = pocs.Pocs[pocs.Runs[row.RunId].PocId];
        return row with { Project = poc.Project, TicketId = DeliveryPocMap.KeyOf(poc.Id), TicketTitle = poc.Title };
    }
}
