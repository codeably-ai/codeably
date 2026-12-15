using System.Text.Json.Nodes;
using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a SendMessage as read — the conversation it continues (taskId or contextId; none opens one), what
/// it says (the text parts) or decides (a data part {decide}), the project a new one opens on (metadata.project),
/// whether it returns before the turn settles, and how much history the answer carries.
/// </summary>
internal sealed record A2aSendRequest(
    string? Conversation, string? Text, TalkDecision? Decide, string? Project, bool ReturnImmediately, int? HistoryLength)
{
    public string Says => Decide?.Word ?? Text!;

    public static A2aSendRequest Read(JsonObject parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var message = A2aParams.Object(parameters, "message", "message") ?? throw A2aErrors.Params("message is required.");
        var (text, decide) = A2aSendParts.Read(message["parts"]);
        var taskId = A2aParams.Text(message, "taskId", "message.taskId");
        var contextId = A2aParams.Text(message, "contextId", "message.contextId");
        if (taskId is not null && contextId is not null && taskId != contextId)
            throw A2aErrors.Params("message.taskId and message.contextId name one conversation here; send one of them, or both alike.");
        var conversation = taskId ?? contextId;
        if (conversation is null && decide is not null)
            throw A2aErrors.Params("A decide names the conversation its draft was offered in: send message.taskId.");
        var configuration = A2aParams.Object(parameters, "configuration", "configuration");
        var project = A2aParams.Text(A2aParams.Object(parameters, "metadata", "metadata"), "project", "metadata.project")
            ?? A2aParams.Text(A2aParams.Object(message, "metadata", "message.metadata"), "project", "message.metadata.project");
        return new A2aSendRequest(conversation, text, decide, project,
            A2aParams.Flag(configuration, "returnImmediately", "configuration.returnImmediately"),
            A2aParams.Count(configuration, "historyLength", "configuration.historyLength"));
    }
}
