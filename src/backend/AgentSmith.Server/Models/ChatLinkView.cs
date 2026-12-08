namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153a: what the link page shows of a code — the platform and the chat account it links. Never the link
/// code and never a token secret. 2026-12-07-8c7f: once confirmed, the six-digit code the chat account types to finish
/// the link, and <see cref="ExpiresAt"/> is when that code stops working.
/// </summary>
public sealed record ChatLinkView(
    string Platform, string ChatUserId, string? ChatUserName, DateTimeOffset ExpiresAt, string? ConfirmationCode = null)
{
    /// <summary>Never the confirmation code: a record's generated text would print it.</summary>
    public override string ToString() => $"{nameof(ChatLinkView)} {{ Platform = {Platform}, ChatUserId = {ChatUserId} }}";
}
