namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-07-77d3e: what a preview's dev server answered a sync — its status and body (JSON {written, deleted,
/// installed}, or why it refused), or no status with the reason the request failed.</summary>
public sealed record PocPreviewSyncAnswer(int? Status, string Said)
{
    public bool Succeeded => Status is >= 200 and < 300;
}
