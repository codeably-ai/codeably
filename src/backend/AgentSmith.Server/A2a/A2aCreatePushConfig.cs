using AgentSmith.Server.Services.A2a;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: CreateTaskPushNotificationConfig — a webhook of the caller's on an open task they can read, checked
/// by <see cref="A2aPushPolicy"/> once the task is known readable, stored with its credentials and token sealed (one
/// transaction), answered without them. On a task whose turn is WORKING, it starts or joins the caller's push watch on
/// it, so the turn's end reaches the webhook.
/// </summary>
internal sealed class A2aCreatePushConfig(
    A2aConversationTasks tasks, A2aPushPolicy policy, IA2aPushTargets targets, A2aPushWatches watches) : IA2aMethod
{
    internal const string FallbackSetter = "an A2A client";

    public string Name => "CreateTaskPushNotificationConfig";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        policy.Require(call);
        var config = A2aPushConfigRequest.Read(call.Params, "params");
        var task = config.TaskId ?? throw A2aErrors.Params("taskId is required: the task the push notification config is on.");
        var view = await tasks.OpenViewAsync(task, call.Authorization, ct);
        var owner = call.OwnerOn(task, view) ?? throw A2aErrors.NotFound(task);
        await policy.CheckAsync(config, owner, call, ct);
        var stored = await AddAsync(targets, Input(config, owner), call, ct);
        if (A2aTaskState.Of(view, null) == A2aTaskStates.Working) watches.Start(A2aPushWatchStart.Of(task, null, call));
        return A2aPushConfigAnswer.Of(stored);
    }

    /// <summary>The owner's webhook to store on the conversation; an id the client gave none of is minted.</summary>
    public static A2aPushTargetInput Input(A2aPushConfigRequest config, A2aPushOwner owner)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(owner);
        return new(owner.DialogId, owner.SessionId, owner.Registrant, config.Id ?? Guid.NewGuid().ToString("N"), config.Url,
            config.Scheme, config.Credentials, config.Token);
    }

    /// <summary>Stores it as the caller; a create that lost a race for the same id is refused as a duplicate.</summary>
    public static async Task<A2aPushTarget> AddAsync(IA2aPushTargets targets, A2aPushTargetInput input, A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(call);
        try
        {
            return await targets.AddAsync(input, call.Caller ?? FallbackSetter, ct);
        }
        catch (A2aPushConflictException)
        {
            throw A2aPushPolicy.Duplicate(input.DialogId, input.ConfigId);
        }
    }
}
