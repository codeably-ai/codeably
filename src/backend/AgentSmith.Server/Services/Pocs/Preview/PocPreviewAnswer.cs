namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: POST /api/pocs/{pocId}/preview/wake — the preview's state and the wake run under way, if any.</summary>
internal sealed record PocPreviewAnswer(long PocId, string? State, string? RunId);
