using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80c: DeleteTaskPushNotificationConfig — one of the caller's webhooks and its sealed values removed
/// together; the result is an empty object, also for an id the caller holds none of on that task (A2A §3.1.10: the
/// webhook is gone either way).</summary>
internal sealed class A2aDeletePushConfig(A2aPushAccess access, Services.A2a.IA2aPushTargets targets) : IA2aMethod
{
    public string Name => "DeleteTaskPushNotificationConfig";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var owner = await access.ReadableAsync(call, ct);
        await targets.DeleteAsync(owner, A2aParams.RequiredText(call.Params, "id"), ct);
        return new JsonObject();
    }
}
