using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.A2a;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: push around a send (SendMessage, SendStreamingMessage). Before it, a
/// configuration.taskPushNotificationConfig is checked as a Create would be (push on, a task the caller reads, the cap,
/// the url), so a refusal never follows an accepted message. After the await-until-open, the inline config is stored on the opened conversation's
/// session, and a task holding webhooks starts or joins its push watch from the send's mark. The message was accepted
/// by then, so a failure here is logged, never answered: the caller would send it again and start a second turn.
/// </summary>
internal sealed class A2aPushOnSend(
    A2aConversationTasks tasks, A2aPushPolicy policy, IA2aPushTargets targets, A2aPushWatches watches, ILogger<A2aPushOnSend> logger)
{
    private const string Field = "configuration.taskPushNotificationConfig";

    /// <summary>The send's inline config, checked; null when it carries none.</summary>
    public async Task<A2aPushConfigRequest?> BeforeAsync(A2aSendRequest request, A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(call);
        var configuration = A2aParams.Object(call.Params, "configuration", "configuration");
        if (A2aParams.Object(configuration, "taskPushNotificationConfig", Field) is not { } node) return null;
        policy.Require(call);
        var config = A2aPushConfigRequest.Read(node, Field);
        var owner = request.Conversation is { } task // -32001 before any count
            ? call.OwnerOn(task, await tasks.OpenViewAsync(task, call.Authorization, ct)) ?? throw A2aErrors.NotFound(task)
            : null;
        await policy.CheckAsync(config, owner, call, ct);
        return config;
    }

    /// <summary>Stores the inline config and starts the task's watch; <paramref name="view"/> is the await-until-open's.</summary>
    public async Task AfterAsync(string task, TalkView? view, TalkMark landed, A2aPushConfigRequest? inline, A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        if (!call.Settings.A2aPushEnabled) return;
        try
        {
            if (inline is not null && !await StoreAsync(task, view, inline, call, ct)) return;
            if (call.OwnerOn(task, view) is { } owner && await targets.CountAsync(owner, ct) > 0)
                watches.Start(A2aPushWatchStart.Of(task, landed, call));
        }
        catch (Exception failed) when (failed is not OperationCanceledException)
        {
            logger.LogError(failed, "Push for the message accepted on A2A task {Task} could not be set up", task);
        }
    }

    private async Task<bool> StoreAsync(string task, TalkView? view, A2aPushConfigRequest inline, A2aCall call, CancellationToken ct)
    {
        if (view is not { Open: true } || call.OwnerOn(task, view) is not { } owner)
        {
            logger.LogWarning("The push notification config sent with a message on A2A task {Task} was not stored: the "
                + "conversation was not open within {Key}; register it with CreateTaskPushNotificationConfig", task, A2aBudget.Key);
            return false;
        }
        await A2aCreatePushConfig.AddAsync(targets, A2aCreatePushConfig.Input(inline, owner), call, ct);
        return true;
    }
}
