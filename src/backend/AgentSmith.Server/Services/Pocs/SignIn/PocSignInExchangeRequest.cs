using System.Text.Json.Serialization;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: what a guard posts to the exchange — the code from its callback and its own state.</summary>
internal sealed record PocSignInExchangeRequest(
    [property: JsonPropertyName("code")] string? Code,
    [property: JsonPropertyName("state")] string? State);
