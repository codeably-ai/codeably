namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153b: a chat message as a thread window reads it — where, from whom, and what. 2026-12-07-dce3b:
/// and, on Teams, the tenant it came from, which a private reply to its writer needs.</summary>
public sealed record ChatThreadMessage(
    string Platform, string ChannelId, string? ThreadId, string UserId, string Text, bool IsDirectMessage = false,
    string? UserName = null, string? Tenant = null)
{
    public ChatAccount Account => new(Platform, UserId, UserName);

    public ChatPrivateAddress Writer => new(Account, Tenant);
}
