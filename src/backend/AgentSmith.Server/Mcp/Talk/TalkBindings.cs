namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: the two routes talk calls — the message route the dashboard's composer and work_it_out post to,
/// a decision included as the card sends it, and the conversation's view, which the page reads after every message.
/// </summary>
internal static class TalkBindings
{
    internal const string Conversation = "conversation";
    internal const string Message = "message";
    internal const string Project = "project";
    internal const string ProposalId = "proposal_id";
    internal const string Since = "since"; // 2026-12-11-470dc: talk's cursor; no route takes it

    public static McpBinding Messages { get; } = McpBinding.Post("say", "/api/spec-dialog/messages",
        McpArgument.Body(Conversation, "dialogId"), McpArgument.Body(Message, "text"), McpArgument.Body(Project),
        McpArgument.Body(ProposalId, "proposalId"));

    public static McpBinding View { get; } =
        McpBinding.Get("read", "/api/spec-dialog/{dialogId}", McpArgument.Path(Conversation, "dialogId"));
}
