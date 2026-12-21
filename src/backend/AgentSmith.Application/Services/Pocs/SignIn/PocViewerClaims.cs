namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: what x-codeably-viewer says — the PoC, the person's sub and display name, and when it ends
/// (unix seconds).</summary>
public sealed record PocViewerClaims(long PocId, string Principal, string Name, long Expires);
