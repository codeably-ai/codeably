namespace AgentSmith.Server.Models;

/// <summary>2026-12-06-d153b: a button clicked on a card in a chat thread — the card's question id and the answer.</summary>
public sealed record ChatThreadClick(
    string Platform, string ChannelId, string? ThreadId, string UserId, string QuestionId, string Answer)
{
    public ChatAccount Account => new(Platform, UserId);
}
