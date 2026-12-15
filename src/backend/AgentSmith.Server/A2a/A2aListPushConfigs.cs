namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: ListTaskPushNotificationConfigs — the caller's own webhooks on a task they can read, oldest first, without credentials or token. A
/// task holds at most dialogue.a2a_push_configs_per_task, so a page is all of them unless pageSize asks for fewer; the
/// page token is the id of the last config served.
/// </summary>
internal sealed class A2aListPushConfigs(A2aPushAccess access, Services.A2a.IA2aPushTargets targets) : IA2aMethod
{
    public string Name => "ListTaskPushNotificationConfigs";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var owner = await access.ReadableAsync(call, ct);
        var size = A2aParams.Count(call.Params, "pageSize", "pageSize") is { } asked and > 0 ? asked : int.MaxValue;
        var after = A2aParams.Text(call.Params, "pageToken", "pageToken");
        var all = await targets.ListAsync(owner, ct);
        var start = after is null ? 0 : all.ToList().FindIndex(t => t.ConfigId == after) + 1;
        if (after is not null && start == 0)
            throw A2aErrors.Params("pageToken is not a token ListTaskPushNotificationConfigs gave; send the nextPageToken of the page before.");
        var page = all.Skip(start).Take(size).ToList();
        var next = start + page.Count < all.Count ? page[^1].ConfigId : string.Empty;
        return new A2aPushConfigList([.. page.Select(A2aPushConfigAnswer.Of)], next);
    }
}
