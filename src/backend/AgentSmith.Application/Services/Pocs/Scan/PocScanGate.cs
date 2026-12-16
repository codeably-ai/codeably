using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Pocs.Scan;

/// <summary>
/// 2026-11-23-933dc: scans a revision and records what the rules decided. A blocked verdict stores the verdict and the
/// agent's explanation, blocks a PoC that never reached ready and ends the run blocked, nothing committed. An overrule
/// run passes only when every block is a vulnerability whose id the overrules lifted under 'code'; a new or secret block
/// stores the new verdict and stays blocked. A passing revision is validated (or overruled), and a blocked PoC goes back
/// to importing. 2026-12-15-1de8a: the verdict is recorded before the explanation is asked for, and the explanation's
/// prompt is held to pocs.scan.explain_max_chars.
/// </summary>
public sealed class PocScanGate(
    PocCodeScanner scanner, PocScanExplanation explanation, IPocScanStore store, PocOverruledPublisher overruled,
    PocsConfigSource config, TimeProvider clock)
{
    public async Task<CommandResult> RunAsync(PocCodeScanContext context, PocScanSubject subject, CancellationToken ct)
    {
        var scan = config.Current().Scan;
        var started = clock.GetUtcNow();
        var (verdict, failure) = await scanner.ScanAsync(context.Project, subject, scan, ct);
        var timed = Timed(started); // 2026-12-02-765fe
        if (verdict is null) return CommandResult.Fail($"The code scan of revision {subject.Revision} of '{subject.PocName}' could not run: {failure}");
        var lifted = PocOverruledIds.FromJson(subject.OverruledIdsJson).Of(PocScanStages.Code);
        if (Passes(verdict, lifted, context.Seeds.Overrule)) return await PassAsync(context, subject, verdict, timed, ct);
        // 2026-12-15-1de8a: the verdict first, so a failed or cancelled explanation never costs the findings.
        await store.RecordVerdictAsync(timed(new PocScanOutcome(subject.PocId, subject.Revision, PocRevisionStates.Blocked, verdict.ToJson(), null)), ct);
        var explained = await explanation.ExplainAsync(subject.PocName, verdict, context.Project.Agent,
            PipelineCostTracker.GetOrCreate(context.Pipeline), scan.ExplainMaxChars, ct);
        if (explained.Text is { } text) await store.RecordExplanationAsync(subject.PocId, subject.Revision, text, ct);
        return CommandResult.Fail($"Revision {subject.Revision} of '{subject.PocName}' is blocked by {verdict.Blocks.Count} "
            + $"finding(s); nothing was committed.{(explained.Failure is { } why ? $" No explanation was written: {why}" : string.Empty)}"
            + (explained.Omitted > 0 ? $" The explanation left {explained.Omitted} finding(s) out to stay within "
                + $"{PocScanConfig.ExplainMaxCharsKey} ({scan.ExplainMaxChars} characters); the revision page lists them (past "
                + $"{PocScanConfig.NotesPerRuleKey} notes of one rule, as a count)." : string.Empty));
    }

    private static bool Passes(PocScanVerdict verdict, IReadOnlyList<string> lifted, bool overrule) =>
        !verdict.IsBlocked
        || (overrule && verdict.Blocks.All(b => b.Kind == PocScanFindingKinds.Vulnerability && lifted.Contains(b.Id, StringComparer.Ordinal)));

    // When the scan ended and how long it took, put on the outcome it records.
    private Func<PocScanOutcome, PocScanOutcome> Timed(DateTimeOffset started)
    {
        var ended = clock.GetUtcNow();
        return outcome => outcome with { ScannedAt = ended, ScanMs = (int)Math.Max(0, (ended - started).TotalMilliseconds) };
    }

    private async Task<CommandResult> PassAsync(
        PocCodeScanContext context, PocScanSubject subject, PocScanVerdict verdict, Func<PocScanOutcome, PocScanOutcome> timed, CancellationToken ct)
    {
        var state = verdict.IsBlocked ? PocRevisionStates.Overruled : PocRevisionStates.Validated;
        await store.RecordVerdictAsync(timed(new PocScanOutcome(subject.PocId, subject.Revision, state, verdict.ToJson(), null)), ct);
        if (!verdict.IsBlocked) return CommandResult.Ok($"Revision {subject.Revision} of '{subject.PocName}' passed the code scan ({verdict.Notes.Count} note(s)).");
        var seeds = context.Seeds;
        await overruled.PublishAsync(context.Pipeline, subject.PocId, subject.Revision, PocScanStages.Code, seeds.Actor ?? string.Empty,
            seeds.OverruleReason ?? string.Empty, [.. verdict.Blocks.Select(b => b.Id)], ct);
        return CommandResult.Ok($"Revision {subject.Revision} of '{subject.PocName}' was overruled: {verdict.Blocks.Count} vulnerability block(s) lifted.");
    }
}
