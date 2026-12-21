using AgentSmith.Contracts.Models;

namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>2026-12-20-7534d: what Entra answered a delegated exchange — the access token, the refresh token it rotated to
/// (absent when it sent none), how many seconds the access token lives and the scopes granted. Tokens in redacting holders.</summary>
public sealed record EntraDelegatedAnswer(SecretInput AccessToken, SecretInput? RefreshToken, double ExpiresInSeconds, string Scopes);
