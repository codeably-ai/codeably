namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: the environment the preview's dev server reads (77d3a's settings.js) — the two secrets it
/// guards writes and views with, and the plain switches codeably sets in its ConfigMap poc-config. 2026-12-14-666cd: all
/// five are reserved — a PoC variable of one of these names is refused, so it never shadows the preview's own.</summary>
public static class PocPreviewSecretNames
{
    public const string SyncToken = "POC_SYNC_TOKEN";
    public const string ViewKey = "POC_VIEW_KEY";
    public const string Dev = "POC_DEV";
    public const string FrameAncestors = "POC_FRAME_ANCESTORS";
    public const string SyncMaxBytes = "POC_SYNC_MAX_BYTES";

    public static IReadOnlySet<string> Reserved { get; } =
        new HashSet<string>([SyncToken, ViewKey, Dev, FrameAncestors, SyncMaxBytes], StringComparer.Ordinal);
}
