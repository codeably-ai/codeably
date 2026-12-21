using System.Text.Json.Serialization;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: what the sign-in page posts — the PoC, the guard's state and where the viewer returns to.</summary>
internal sealed record PocSignInCodeRequest(
    [property: JsonPropertyName("poc")] long? Poc,
    [property: JsonPropertyName("state")] string? State,
    [property: JsonPropertyName("return")] string? Return);
