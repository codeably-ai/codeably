namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-06-d153d: how a chat message reached the bot. A mention or a direct message outside a linked thread goes to
/// the front desk; a plain channel message only counts in a thread that shows a conversation.
/// </summary>
public enum ChatEventKind
{
    ChannelMessage,
    Mention,
    DirectMessage,
}
