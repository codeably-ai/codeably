using System.Globalization;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the routes A2A calls beside talk's two (<see cref="TalkBindings"/>) — the work a conversation
/// filed (its artifacts), the delete CancelTask makes, and the caller's conversation list ListTasks reads at its ceiling.
/// </summary>
internal static class A2aBindings
{
    internal const string Session = "session";

    public static McpBinding FiledWork { get; } = McpBinding.Get("filed-work", "/api/spec-dialog/{dialogId}/filed-work",
        McpArgument.Path(TalkBindings.Conversation, "dialogId"));

    public static McpBinding Delete { get; } = McpBinding.Delete("cancel", "/api/spec-dialog/conversations/{sessionId}",
        McpArgument.Path(Session, "sessionId"));

    public static McpBinding Conversations { get; } = McpBinding.Get("list", "/api/spec-dialog/conversations",
        McpArgument.Fixed(McpArgumentSource.Query, "limit",
            SpecDialogConversationList.MaxPageLimit.ToString(CultureInfo.InvariantCulture)));
}
