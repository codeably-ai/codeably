namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: GetTask — the conversation on the id as a task, read from its view now; none open on it is
/// TaskNotFound. historyLength is honoured; the filed work is its artifacts.</summary>
internal sealed class A2aGetTask(A2aConversationTasks tasks) : IA2aMethod
{
    public string Name => "GetTask";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var id = A2aParams.RequiredText(call.Params, "id");
        var historyLength = A2aParams.Count(call.Params, "historyLength", "historyLength");
        var view = await tasks.OpenViewAsync(id, call.Authorization, ct);
        return await tasks.TaskAsync(id, view, sent: null, historyLength, withArtifacts: true, call.Authorization, ct);
    }
}
