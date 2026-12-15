namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: SubscribeToTask — the task as GetTask reads it first, then: WORKING follows the turn to its settled
/// status; INPUT_REQUIRED waits for the transcript to grow (a message the caller sent) and follows that turn, or closes
/// with no update once idle. A task the page leads is CANCELED, a terminal state, so the subscription is refused (-32004);
/// none open on the id is TaskNotFound. On a replica that does not run the turn, the stream sees no milestones and no
/// waiting question until the turn speaks.
/// </summary>
internal sealed class A2aSubscribeToTask(A2aConversationTasks tasks, A2aTaskStream stream) : IA2aStreamingMethod
{
    public string Name => "SubscribeToTask";

    public async Task<A2aEventStream> OpenAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var id = A2aParams.RequiredText(call.Params, "id");
        var view = await tasks.OpenViewAsync(id, call.Authorization, ct);
        if (view.LedByPage)
            throw A2aErrors.Unsupported($"Task {id} is canceled, which is final, so there is nothing to subscribe to: "
                + A2aTaskComposer.TakenOverText, id, A2aTaskStates.Canceled);
        var first = await tasks.TaskAsync(id, view, sent: null, historyLength: null, withArtifacts: true, call.Authorization, ct);
        var awaiting = first.Status.State == A2aTaskStates.InputRequired;
        return new A2aEventStream(first,
            stream.FollowAsync(id, call.Authorization, awaiting ? view.Mark() : null, awaiting, call.Budget.Seconds, ct));
    }
}
