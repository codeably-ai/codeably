using AgentSmith.Contracts.Models;

namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534d: an access token in a redacting holder, or the sentence why there is none.</summary>
public sealed record DelegatedToken(SecretInput? Token, string? Refusal)
{
    public static DelegatedToken Refused(string why) => new(null, why);
}
