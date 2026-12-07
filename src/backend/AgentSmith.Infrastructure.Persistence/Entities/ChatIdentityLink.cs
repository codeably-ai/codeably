namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-06-d153a: one chat account linked to a dashboard sign-in — one row per platform and chat user. It names the
/// personal access token issued for the link by its id; the token's secret is never stored, here or anywhere.
/// </summary>
public sealed class ChatIdentityLink : EntityBase
{
    /// <summary>The chat platform, lower-cased.</summary>
    public string Platform { get; set; } = string.Empty;

    public string ChatUserId { get; set; } = string.Empty;

    /// <summary>The person's sub (name as fallback), as the token's owner subject.</summary>
    public string Subject { get; set; } = string.Empty;

    public string TokenId { get; set; } = string.Empty;

    public DateTimeOffset LinkedAt { get; set; }
}
