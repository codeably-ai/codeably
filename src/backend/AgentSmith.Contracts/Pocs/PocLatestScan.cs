namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-06-6e96a: what a PoC's latest revision's scans came to — whether it is blocked at a stage, and how many blocking
/// findings of its code and image verdicts no overrule lifted.
/// </summary>
public sealed record PocLatestScan(bool Blocked, int Blocks)
{
    /// <summary>The scan of a revision with this blocked stage, these verdicts and these overruled ids.</summary>
    public static PocLatestScan Of(string? blockedStage, string? codeVerdictJson, string? imageVerdictJson, string? overruledIdsJson)
    {
        var lifted = PocOverruledIds.FromJson(overruledIdsJson);
        return new PocLatestScan(blockedStage is not null,
            Open(codeVerdictJson, lifted.Of(PocScanStages.Code)) + Open(imageVerdictJson, lifted.Of(PocScanStages.Image)));
    }

    private static int Open(string? verdictJson, IReadOnlyList<string> lifted) =>
        PocScanVerdict.FromJson(verdictJson)?.Blocks.Count(b => !lifted.Contains(b.Id, StringComparer.Ordinal)) ?? 0;
}
