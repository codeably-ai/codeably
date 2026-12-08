using AgentSmith.Server.Models;

namespace AgentSmith.Server.Services.SpecDialog;

/// <summary>
/// 2026-09-17-042ee: where a push for one design conversation goes. Three channels — the outcome,
/// the reading and the activity one — answered it with private methods of their own; a rule
/// stated three times is a rule that can end up meaning three things. 2026-12-06-d153c: whether a
/// push goes at all left with the chat-platform sessions — every session is the dashboard's.
/// </summary>
internal static class DialogTarget
{
    /// <summary>The dialog id a push is addressed to. The dialog id IS the thread id; a
    /// session with no thread is addressed by its channel.</summary>
    public static string Of(ConversationState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return string.IsNullOrEmpty(state.ThreadId) ? state.ChannelId : state.ThreadId;
    }
}
