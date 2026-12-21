namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: POST /api/pocs/{id}/audience/viewers — a person picked from the candidates by subject, or a
/// typed email; exactly one.</summary>
internal sealed record PocViewerRequest(string? Subject, string? Email);
