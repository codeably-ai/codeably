namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: GET /api/pocs/{pocId}/preview/url — the iframe src with its short-lived view token and when the
/// token expires; the dev server turns it into its own session cookie.</summary>
internal sealed record PocPreviewUrlAnswer(string Url, DateTimeOffset ExpiresAt);
