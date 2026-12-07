namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: a message into an open conversation or a series' chat — the dashboard's message box.</summary>
internal sealed class SendMessageTool : IMcpToolDefinition
{
    public McpTool Tool { get; } = new(
        "send_message",
        "Says something in an open conversation or series chat; a turn can start runs. read_conversation reads "
        + "the reply.",
        Selector: null,
        [McpToolParameters.DialogId, McpToolParameters.Text, McpToolParameters.Origin], // d153b: origin
        [
            McpBinding.Post(null, "/api/spec-dialog/messages",
                McpArgument.Body("dialog_id", "dialogId"), McpArgument.Body("text"), McpArgument.Body("origin")),
        ],
        McpToolEffect.Act);
}
