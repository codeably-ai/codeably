namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2b: an open Work it out conversation — the view, its series and the work it filed.
/// 2026-12-11-470dc: the view after a step cursor (since_seq), its projects and transcript only when included.</summary>
internal sealed class ReadConversationTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "read_conversation",
        "Your open Work it out conversation or series chat: view, series, filed work",
        "aspect",
        [
            McpToolParameters.Aspect,
            new("dialog_id", McpParameterType.String, "From find kind=conversation."),
            new("since_seq", McpParameterType.Integer, "Newer turn steps; include: projects,transcript"),
            new("include", McpParameterType.String, string.Empty),
        ],
        [
            McpBinding.Get("view", "/api/spec-dialog/{dialogId}", McpArgument.Path("dialog_id", "dialogId"),
                McpArgument.Query("since_seq", "sinceSeq"), McpArgument.Query("include")),
            McpBinding.Get("series", "/api/spec-dialog/{dialogId}/series", McpArgument.Path("dialog_id", "dialogId")),
            McpBinding.Get("filed_work", "/api/spec-dialog/{dialogId}/filed-work", McpArgument.Path("dialog_id", "dialogId")),
        ]);
}
