namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-07-dce3b: the person a reply goes to privately — their chat account (the user id and, on Teams, the display
/// name) and, on Teams, the tenant the activity came from.
/// </summary>
public sealed record ChatPrivateAddress(ChatAccount Account, string? Tenant = null)
{
    /// <summary>A pointer sentence, written as it reads after a name and a comma: addressed by name when the platform
    /// sent one, otherwise standing alone with its first letter raised.</summary>
    public string Pointer(string sentence) => Account.ChatUserName is { Length: > 0 } name
        ? $"{name}, {sentence}"
        : char.ToUpperInvariant(sentence[0]) + sentence[1..];
}
