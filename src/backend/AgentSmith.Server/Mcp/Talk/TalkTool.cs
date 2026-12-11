namespace AgentSmith.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: talk as tools/list offers it — its text, its arguments (2026-12-11-470dc: since, the fifth) and the two routes it calls.
/// <see cref="TalkCaller"/> answers its calls.</summary>
internal sealed class TalkTool : IMcpToolDefinition
{
    private const string DecideSchema =
        """{"type":"object","properties":{"proposal_id":{"type":"string"},"decision":{"type":"string","enum":["approve","reject"]}},"required":["proposal_id","decision"]}""";

    public McpTool Tool { get; } = new(
        TalkCaller.ToolName,
        "Talks with codeably in plain language and answers its reply as text. First call: project and message. Then: "
        + "conversation and message, or conversation alone for a reply still running. A message sent mid-turn is queued, "
        + "as in the dashboard. decide approves or rejects an offered draft by its proposal id.",
        Selector: null,
        [
            new(TalkBindings.Message, McpParameterType.String, "What you say, in plain language."),
            new(TalkBindings.Project, McpParameterType.String, "First call only: the project to talk about."),
            new(TalkBindings.Conversation, McpParameterType.String, "The conversation id talk answered with."),
            new("decide", McpParameterType.String, "Your decision on an offered draft; approve files it.", Schema: DecideSchema),
            new(TalkBindings.Since, McpParameterType.Integer,
                "The since a still-running answer gave: the next answer lists only what the turn did after it."),
        ],
        [TalkBindings.Messages, TalkBindings.View],
        McpToolEffect.Act);
}
