using AgentSmith.Contracts.Models;

namespace AgentSmith.Infrastructure.Services.Delegated;

/// <summary>2026-12-20-7534d: the Entra client a delegated exchange runs as — its tenant, client id and secret (a redacting
/// holder) — and the scopes it asks for.</summary>
public sealed record EntraDelegatedClient(string Tenant, string ClientId, SecretInput ClientSecret, string Scope);
