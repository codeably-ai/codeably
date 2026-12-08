namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-07-77d3e: whether a claim won a PoC's preview gate; a lost one names the run holding it, or says that
/// pocs.preview.max_awake previews are already awake.</summary>
public sealed record PocPreviewClaim(bool Won, string? LiveRunId, bool Full)
{
    public static PocPreviewClaim Taken { get; } = new(true, null, false);

    public static PocPreviewClaim HeldBy(string? runId) => new(false, runId, false);

    public static PocPreviewClaim NoSlot { get; } = new(false, null, true);
}
