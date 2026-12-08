namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>
/// 2026-12-06-d153a: a link code handed to a chat user in a direct message, kept as its SHA-256 only; it is worth
/// nothing after <see cref="ExpiresAt"/>. 2026-12-07-8c7f: the page's confirmation turns it into a pending confirmation —
/// a six-digit code kept as its HMAC, the grant the token will carry, and the attempts spent — which the chat account
/// completes, and takes, by typing the code in its direct message.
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

    /// <summary>2026-12-07-8c7f: lower-case hex of the six-digit code's HMAC once confirmed on the page; null before.</summary>
    public string? ConfirmationHash { get; set; }

    /// <summary>2026-12-07-8c7f: wrong codes typed against the confirmation, counted before each comparison.</summary>
    public int ConfirmationAttempts { get; set; }

    /// <summary>2026-12-07-8c7f: what the token will carry, as JSON, once confirmed; null before.</summary>
    public string? Grant { get; set; }
}
