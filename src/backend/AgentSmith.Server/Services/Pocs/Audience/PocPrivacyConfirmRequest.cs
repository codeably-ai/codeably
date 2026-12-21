namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: POST /api/pocs/{id}/audience/confirm — the token of the notice the maker read.</summary>
internal sealed record PocPrivacyConfirmRequest(string? Token);
