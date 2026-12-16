using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Scan;

/// <summary>
/// 2026-11-23-933dc: the ONE decision of a PoC's code scan — every pattern hit through <see cref="PocSecretRule"/>,
/// every dependency vulnerability through <see cref="PocVulnerabilityRule"/>, the scans' own notes kept as notes. It
/// takes no explanation: what the agent writes about a verdict can never change it. 2026-12-16-9803: a rule's notes past
/// pocs.scan.notes_per_rule fold into one note that counts them; blocks and the scans' own notes are never folded.
/// </summary>
public sealed class PocBlockRules(PocSecretRule secrets, PocVulnerabilityRule vulnerabilities, PocFindingIds ids)
{
    public PocScanVerdict Decide(
        IReadOnlyList<PocPatternHit> hits, IReadOnlyList<PocVulnerability> found, IReadOnlyList<PocScanFinding> notes,
        PocScanConfig config)
    {
        ArgumentNullException.ThrowIfNull(hits);
        ArgumentNullException.ThrowIfNull(found);
        ArgumentNullException.ThrowIfNull(notes);
        ArgumentNullException.ThrowIfNull(config);
        var occurrences = new Dictionary<string, int>(StringComparer.Ordinal);
        var judged = hits.Select(h => secrets.Judge(h, Next(occurrences, $"{h.PatternId}|{h.File}|{h.Line}"), config))
            .Concat(found.Select(v => vulnerabilities.Judge(v, config)))
            .DistinctBy(f => f.Id)
            .ToList();
        return new PocScanVerdict(
            [.. judged.Where(f => f.Kind != PocScanFindingKinds.Note)],
            [.. Bounded([.. judged.Where(f => f.Kind == PocScanFindingKinds.Note)], config.NotesPerRule), .. notes]);
    }

    // The notes in scan order, each rule's first `bound`; then one note per rule that had more, counting the rest.
    private IEnumerable<PocScanFinding> Bounded(IReadOnlyList<PocScanFinding> judgedNotes, int bound)
    {
        var listed = new Dictionary<string, int>(StringComparer.Ordinal);
        var folded = new Dictionary<string, List<PocScanFinding>>(StringComparer.Ordinal);
        foreach (var note in judgedNotes)
        {
            if (Next(listed, note.RuleId) < bound) yield return note;
            else if (folded.TryGetValue(note.RuleId, out var rest)) rest.Add(note);
            else folded[note.RuleId] = [note];
        }
        foreach (var (rule, rest) in folded) yield return Fold(rule, rest, bound);
    }

    private PocScanFinding Fold(string rule, IReadOnlyList<PocScanFinding> rest, int bound)
    {
        var first = rest[0];
        var files = rest.Select(f => f.File).Distinct(StringComparer.Ordinal).Count();
        return new PocScanFinding(ids.Note("fold|" + rule), PocScanFindingKinds.Note, rule, first.File, null,
            $"{rest.Count} more '{first.Title}' note(s) in {files} file(s), not listed",
            $"Only the first {bound} notes of rule '{rule}' are listed: {PocScanConfig.NotesPerRuleKey} is {bound}, so a "
            + $"verdict stays readable and small. The other {rest.Count} are in {files} file(s), the first {first.File}.",
            null, null, []);
    }

    private static int Next(Dictionary<string, int> occurrences, string key)
    {
        var n = occurrences.GetValueOrDefault(key);
        occurrences[key] = n + 1;
        return n;
    }
}
