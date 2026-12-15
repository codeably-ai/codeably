using AgentSmith.Application.Services.Browser;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Services.A2a;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: whether push is offered (dialogue.a2a_push_enabled and a master key to seal a webhook's credentials),
/// and whether a webhook may be registered on a task the caller has already been found to read: at most
/// dialogue.a2a_push_configs_per_task of the caller's own per task (another caller's neither count nor show), an id the
/// caller does not hold on it yet, and an https url whose host resolves to public addresses only (<see cref="RenderUrlGuard"/>, which
/// admits http, so https is checked first). A refusal is -32602, worded for push.
/// </summary>
internal sealed class A2aPushPolicy(IA2aPushTargets targets, RenderUrlGuard guard)
{
    internal const string EnabledKey = "dialogue.a2a_push_enabled";
    internal const string CapKey = "dialogue.a2a_push_configs_per_task";
    internal const string TimeoutKey = "dialogue.a2a_push_timeout_seconds";

    public bool Offered(DialogueGlobalConfig dialogue)
    {
        ArgumentNullException.ThrowIfNull(dialogue);
        return dialogue.A2aPushEnabled && targets.Unavailable is null;
    }

    /// <summary>Throws -32003 naming why push is off.</summary>
    public void Require(A2aCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (!call.Settings.A2aPushEnabled) throw A2aErrors.PushNotifications($"the operator has not turned them on ({EnabledKey})");
        if (targets.Unavailable is not null)
            throw A2aErrors.PushNotifications("no master key is configured to seal a webhook's credentials");
    }

    /// <summary>The webhook may be registered by <paramref name="owner"/> (none: a conversation the send opens), on a task
    /// the caller reads: the cap and the ids are only checked once that is known, and count the caller's own alone.</summary>
    public async Task CheckAsync(A2aPushConfigRequest config, A2aPushOwner? owner, A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(call);
        await CheckUrlAsync(config.Url, ct);
        if (owner is null) return;
        var cap = call.Settings.A2aPushConfigsPerTask;
        if (await targets.CountAsync(owner, ct) >= cap)
            throw A2aErrors.Params($"You hold the most push notification configs one caller may hold on task {owner.DialogId} "
                + $"({CapKey} = {cap}): every update of a task is POSTed to each of them. Delete one first.");
        if (config.Id is { } id && await targets.FindAsync(owner, id, ct) is not null) throw Duplicate(owner.DialogId, id);
    }

    private async Task CheckUrlAsync(string url, CancellationToken ct)
    {
        if (url.Length > A2aPushColumns.Url) throw Refused($"it is longer than {A2aPushColumns.Url} characters");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw Refused("it is not an https address; push sends Authorization and conversation content, never in clear");
        if (await guard.RefusalForAsync(uri, ct) is { } refusal) throw Refused(refusal);
    }

    /// <summary>The caller holds a webhook by that id on the task already.</summary>
    public static A2aRpcException Duplicate(string task, string id) =>
        A2aErrors.Params($"You already hold a push notification config {id} on task {task}; delete it first, or send another id.");

    private static A2aRpcException Refused(string why) =>
        A2aErrors.Params($"The push notification url is refused: {why}. A webhook is an https address whose host resolves to public addresses only.");
}
