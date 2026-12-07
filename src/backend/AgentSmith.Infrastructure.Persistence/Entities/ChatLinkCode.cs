namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-06-d153a: a link code handed to a chat user in a direct message, kept as its SHA-256 only. Single use: a
/// confirmation deletes it; it is worth nothing after <see cref="ExpiresAt"/>.
/// </summary>
public sealed class ChatLinkCode : EntityBase
{
    /// <summary>Lower-case hex of the code's SHA-256.</summary>
    public string CodeHash { get; set; } = string.Empty;

    /// <summary>The chat platform, lower-cased.</summary>
    public string Platform { get; set; } = string.Empty;

    public string ChatUserId { get; set; } = string.Empty;

    /// <summary>The chat account's display name when the platform sends one (Teams); empty otherwise.</summary>
    public string ChatUserName { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }
}
