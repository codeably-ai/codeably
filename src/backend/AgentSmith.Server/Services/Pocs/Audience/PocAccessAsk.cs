using System.Text.Json.Serialization;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: POST /api/poc-sign-in/access-requests — the PoC a refused person asks to view.</summary>
internal sealed record PocAccessAsk([property: JsonPropertyName("poc")] long? Poc);
