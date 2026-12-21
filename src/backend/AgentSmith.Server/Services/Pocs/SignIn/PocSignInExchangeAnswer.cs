using System.Text.Json.Serialization;

namespace AgentSmith.Server.Services.Pocs.SignIn;

/// <summary>2026-12-20-7534a: the exchange's answer — who signed in, and when their guard session ends (unix seconds,
/// pocs.sign_in.session_hours from now).</summary>
internal sealed record PocSignInExchangeAnswer(
    [property: JsonPropertyName("user")] PocSignInUser User,
    [property: JsonPropertyName("expires")] long Expires);
