using AgentSmith.Server.Models;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: the statusUpdate events a stream sends besides the settled one the composer builds — a WORKING
/// update per milestone line (the count of those not listed first, when one read found more than are listed), WORKING
/// when a turn starts after a reply, CANCELED for a conversation closed or deleted mid-stream, and the WORKING update
/// that ends an idle stream naming the wait, its reason and its key.
/// </summary>
internal static class A2aStreamUpdates
{
    public static IEnumerable<A2aStreamEvent> Milestones(string id, TurnMilestones done)
    {
        ArgumentNullException.ThrowIfNull(done);
        IReadOnlyList<string> lines = done.Earlier > 0 ? [$"{done.Earlier} earlier milestones not listed", .. done.Lines] : done.Lines;
        return lines.Select((line, index) => Says(id, A2aTaskStates.Working, $"{id}:step:{done.Cursor}:{index}", line));
    }

    public static A2aStreamEvent Working(string id) => A2aStreamEvent.Of(id, new A2aTaskStatus(A2aTaskStates.Working));

    public static A2aStreamEvent Closed(string id) => Says(id, A2aTaskStates.Canceled, $"{id}:closed",
        $"Conversation {id} is not open any more: it was closed or deleted, so no turn runs in it. Send a message without "
        + "a taskId to open a new one.");

    /// <summary>The idle close; a conversation not open yet (SUBMITTED) has no turn to subscribe to, so it points to
    /// GetTask, or to a new send should the conversation never open.</summary>
    public static A2aStreamEvent Idle(string id, int seconds, bool open) => Says(id, A2aTaskStates.Working, $"{id}:idle",
        $"No change for {seconds} seconds ({A2aBudget.Key}), so this stream closes: a turn whose process stopped would "
        + "otherwise hold it open for good. " + (open
            ? $"The turn may still be running; call SubscribeToTask with id \"{id}\" to follow it again, or GetTask for its state."
            : $"The conversation has not opened yet; call GetTask with id \"{id}\" for its state, and if it answers -32001, "
                + "send the message again without a taskId."));

    private static A2aStreamEvent Says(string id, string state, string messageId, string text) => A2aStreamEvent.Of(id,
        new A2aTaskStatus(state, new A2aMessage(messageId, A2aTaskStates.RoleAgent, [A2aPart.OfText(text)], id, id)));
}
