using AgentSmith.Server.Services.A2a;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: what Get, List and Delete check first — push is on (else -32003), and the task named by params.taskId
/// is a conversation the caller can read now (else -32001). Readable is enough: a closed conversation's webhooks can still
/// be read and withdrawn. A task id with no conversation behind it holds no webhooks and is -32001 too. What they then
/// see is the caller's own webhooks on that conversation alone.
/// </summary>
internal sealed class A2aPushAccess(A2aConversationTasks tasks, A2aPushPolicy policy)
{
    public async Task<A2aPushOwner> ReadableAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        policy.Require(call);
        var task = A2aParams.Text(call.Params, "taskId", "taskId")
            ?? throw A2aErrors.Params("taskId is required: the task the push notification config is on.");
        return call.OwnerOn(task, await tasks.ViewAsync(task, call.Authorization, ct)) ?? throw A2aErrors.NotFound(task);
    }

    public static A2aRpcException NotFound(string task, string id) =>
        A2aErrors.NotFound(task, $"You hold no push notification config {id} on task {task}.");
}
