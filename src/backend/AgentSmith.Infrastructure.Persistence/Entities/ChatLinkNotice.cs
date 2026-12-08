namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-06-d153a: that a chat user was told once, in a channel, to send a direct message to link their account —
/// one row per platform and chat user, so the line is never repeated, on any replica.
/// </summary>
public sealed class ChatLinkNotice : EntityBase
{
    /// <summary>The chat platform, lower-cased.</summary>
    public string Platform { get; set; } = string.Empty;

    public string ChatUserId { get; set; } = string.Empty;

    public DateTimeOffset SentAt { get; set; }
}
