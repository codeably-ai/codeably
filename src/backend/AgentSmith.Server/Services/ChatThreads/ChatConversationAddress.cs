using AgentSmith.Server.Services.ChatIdentity;

namespace AgentSmith.Server.Services.ChatThreads;

/// <summary>2026-12-06-d153b: where a conversation is opened on the dashboard — the address its own list links to.</summary>
internal sealed class ChatConversationAddress(ChatLinkAvailability availability)
{
    /// <summary>The page of this conversation at this dialog, or null without <c>dialogue.dashboard_url</c>.</summary>
    public string? For(string sessionId, string dialogId) => availability.LinkBase() is { } site
        ? $"{site}/spec-dialog?open={Uri.EscapeDataString(sessionId)}&on={Uri.EscapeDataString(dialogId)}"
        : null;
}
