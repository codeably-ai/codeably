namespace AgentSmith.Contracts.Commands;

public static partial class PipelinePresets
{
    /// <summary>2026-12-07-77d3e: the run that wakes a chat-built PoC's preview app — its own render, seal, commit and
    /// follow on the file &lt;poc&gt;-preview.yaml, then the PoC's folder synced into it. It claims the PoC's preview gate
    /// (the RunId of its Previews row, 2026-12-21-20d2), never the PoC's own, so a running publish never blocks it.</summary>
    public const string PocPreviewWakeName = "poc-preview-wake";

    public static readonly IReadOnlyList<string> PocPreviewWake =
    [
        CommandNames.LoadCatalog, CommandNames.PocPreviewRender, CommandNames.PocPreviewSeal, CommandNames.PocPreviewCommit,
        CommandNames.PocPreviewFollow, CommandNames.PocPreviewSync,
    ];

    /// <summary>2026-12-07-77d3e: the run that puts an idle preview to sleep — rendered at zero replicas and committed; the
    /// sealed secrets the file holds are kept. Started by PocPreviewSleeper.</summary>
    public const string PocPreviewSleepName = "poc-preview-sleep";

    public static readonly IReadOnlyList<string> PocPreviewSleep =
        [CommandNames.LoadCatalog, CommandNames.PocPreviewRender, CommandNames.PocPreviewCommit];
}
