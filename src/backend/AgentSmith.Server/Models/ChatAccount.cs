namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153a: a chat account as a message names it — the platform, the platform's user id, and the display name
/// when the platform sends one (Teams' from.name; Slack sends none).
/// </summary>
public sealed record ChatAccount(string Platform, string ChatUserId, string? ChatUserName = null);
