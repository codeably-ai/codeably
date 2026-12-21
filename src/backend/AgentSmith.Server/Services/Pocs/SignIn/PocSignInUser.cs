using System.Text.Json.Serialization;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the person an exchange names to the guard: the token's sub, email and display name.</summary>
internal sealed record PocSignInUser(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("name")] string Name);
