namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153a: what the link page shows of a code — the platform and the chat account it links — and, once
/// confirmed, the id of the token issued for it. Never the code and never a token secret.
/// </summary>
public sealed record ChatLinkView(
    string Platform, string ChatUserId, string? ChatUserName, DateTimeOffset ExpiresAt, string? TokenId = null);
