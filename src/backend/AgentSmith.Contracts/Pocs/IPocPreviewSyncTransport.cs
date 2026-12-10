namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3e: one POST of a sync tar to a preview's /__codeably/sync with its bearer token, redirects not
/// followed. Never throws for the preview's own failures: a connection error or a timeout is an answer without a status.</summary>
public interface IPocPreviewSyncTransport
{
    Task<PocPreviewSyncAnswer> PostAsync(Uri url, string token, byte[] tar, CancellationToken ct);

    /// <summary>2026-12-10-0bcea: one GET of the preview's /__codeably/sync/status with the same bearer token — how the
    /// latest sync builds (building, ready or failed).</summary>
    Task<PocPreviewSyncAnswer> StatusAsync(Uri url, string token, CancellationToken ct);
}
