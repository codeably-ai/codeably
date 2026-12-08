namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3f: wakes a PoC's preview from a PoC conversation's run — the server's wake (a slot of
/// pocs.preview.max_awake and a queued poc-preview-wake) or the touch of one already up; answers the sentence it said.</summary>
public interface IPocPreviewWakes
{
    Task<string> WakeAsync(long pocId, string actor, CancellationToken ct);
}
