namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153b: a chat message as a thread window reads it — where, from whom, and what.</summary>
public sealed record ChatThreadMessage(
    string Platform, string ChannelId, string? ThreadId, string UserId, string Text, bool IsDirectMessage = false,
    string? UserName = null)
{
    public ChatAccount Account => new(Platform, UserId, UserName);
}
