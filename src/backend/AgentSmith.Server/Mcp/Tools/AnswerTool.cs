namespace AgentSmith.Server.Mcp.Tools;

/// <summary>2026-11-29-c7c2c: answering what waits on you — a parked run's question, a proposal, a series' question.</summary>
internal sealed class AnswerTool : IMcpToolDefinition
{
    private const string Messages = "/api/spec-dialog/messages";

    public McpTool Tool { get; } = new(
        "answer",
        "Answers a parked run question, a proposal (approve or reject) or a series question. "
        + "Secret question: store it on its card. needs_me and read_conversation give the ids.",
        "kind",
        [
            McpToolParameters.Kind,
            McpToolParameters.RunId,
            McpToolParameters.DialogId,
            new("text", McpParameterType.String, "The answer."),
            new("comment", McpParameterType.String, "A note."),
            new("question_id", McpParameterType.String, string.Empty), // 2026-12-07-dce3a: run_question; the list is at its ceiling
            new("proposal_id", McpParameterType.String, "proposal: its id."),
            McpToolParameters.Source, // 2026-12-06-d153b
        ],
        [
            McpBinding.Post("run_question", "/api/runs/{runId}/answer",
                McpArgument.Path("run_id", "runId"), McpArgument.Body("text", "answer"), McpArgument.Body("comment"),
                McpArgument.Body("question_id", "questionId")),
            McpBinding.Post("proposal", Messages, McpArgument.Body("dialog_id", "dialogId"), McpArgument.Body("text"),
                McpArgument.Body("proposal_id", "proposalId"), McpArgument.Body("source")),
            McpBinding.Post("series_question", Messages, McpArgument.Body("dialog_id", "dialogId"), McpArgument.Body("text")),
        ],
        McpToolEffect.Act);
}
