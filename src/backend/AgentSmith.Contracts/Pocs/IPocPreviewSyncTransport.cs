namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3e: one POST of a sync tar to a preview's /__codeably/sync with its bearer token, redirects not
/// followed. Never throws for the preview's own failures: a connection error or a timeout is an answer without a status.</summary>
public interface IPocPreviewSyncTransport
{
    Task<PocPreviewSyncAnswer> PostAsync(Uri url, string token, byte[] tar, CancellationToken ct);
}
