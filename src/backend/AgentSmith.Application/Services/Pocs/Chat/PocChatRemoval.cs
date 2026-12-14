using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a removed PoC's conversations — each one's held build sandbox released, then the conversations
/// closed. 2026-12-14-666cm: and their uploads (images and file sets) deleted; the transcripts stay.</summary>
public sealed class PocChatRemoval(IPocChatStore chats, IHeldSandboxRegister held)
{
    public async Task<string> RemoveAsync(long pocId, CancellationToken ct)
    {
        var conversations = await chats.ConversationsAsync(pocId, ct);
        foreach (var conversation in conversations) await held.ReleaseConversationAsync(conversation, ct);
        var files = await chats.DeleteUploadsAsync(conversations, ct);
        await chats.CloseAsync(pocId, ct);
        return conversations.Count == 0
            ? string.Empty
            : $" Its {conversations.Count} conversation(s) are closed, their build sandboxes released and {files} uploaded file(s) deleted.";
    }
}
