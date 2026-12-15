namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80c: GetTaskPushNotificationConfig — one of the caller's own webhooks on a task they can read,
/// without its credentials or token; one they do not hold is TaskNotFound.</summary>
internal sealed class A2aGetPushConfig(A2aPushAccess access, Services.A2a.IA2aPushTargets targets) : IA2aMethod
{
    public string Name => "GetTaskPushNotificationConfig";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var owner = await access.ReadableAsync(call, ct);
        var id = A2aParams.RequiredText(call.Params, "id");
        return await targets.FindAsync(owner, id, ct) is { } found
            ? A2aPushConfigAnswer.Of(found) : throw A2aPushAccess.NotFound(owner.DialogId, id);
    }
}
