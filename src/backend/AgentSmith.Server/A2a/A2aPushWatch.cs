using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.A2a;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: one task's push watch — the conversation read once per poll with the caller's credential and fed to
/// a <see cref="A2aStreamFollower"/> from the send's mark, as a stream follows it. Every poll that sees the conversation
/// open reads the webhooks anew and POSTs a WORKING statusUpdate to each it has not told yet; once the turn settles it
/// POSTs the settled Task (what GetTask would answer: INPUT_REQUIRED, or CANCELED when the page leads) to each, or a
/// CANCELED task to the webhooks it read last when the conversation was closed or deleted. It ends there, after
/// dialogue.a2a_wait_seconds without a change, or on a read that fails (a 401 or 403 logged naming why), posting nothing.
/// The webhooks are the starting caller's alone, on the conversation the read shows now. A send that joins moves the watch
/// to its mark (<see cref="A2aPushWatchLease"/>): the follower starts over from it, so the settled POST is for the newest
/// message's turn. The slot is given up the moment the follower is done, before the settled POSTs go out, so a message
/// sent meanwhile starts a new watch rather than joining this one; that watch waits for these POSTs first.
/// </summary>
internal sealed class A2aPushWatch(
    TalkRoutes routes, A2aConversationTasks tasks, TurnMilestoneReader milestones, A2aTaskComposer composer,
    IA2aStreamClock clock, IA2aPushTargets targets, A2aPushPoster poster, ILogger<A2aPushWatch> logger)
{
    public async Task RunAsync(A2aPushWatchStart start, A2aPushWatchLease lease, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(start);
        ArgumentNullException.ThrowIfNull(lease);
        await lease.Previous;
        var (followed, follower) = Follow(start, lease);
        IReadOnlyList<A2aPushDelivery> webhooks = [];
        var told = new HashSet<string>(StringComparer.Ordinal);
        while (true)
        {
            await clock.PollAsync(ct);
            if (await ReadAsync(start, ct) is not { } view) return;
            if (!ReferenceEquals(lease.Mark, followed)) (followed, follower) = Follow(start, lease);
            var events = follower.Next(view);
            if (view.Open && start.OwnerOn(view) is { } owner)
                await WorkingAsync(start, webhooks = await targets.DeliveriesAsync(owner, ct), told, ct);
            if (!follower.Done) continue;
            if (!lease.TryRelease(followed)) (followed, follower) = Follow(start, lease);
            else
            {
                if (!Idle(events)) await SettledAsync(start, followed, view, webhooks, ct);
                return;
            }
        }
    }

    // A follower from the lease's mark now — the newest send that joined, or the start's own.
    private (TalkMark? Mark, A2aStreamFollower Follower) Follow(A2aPushWatchStart start, A2aPushWatchLease lease)
    {
        var mark = lease.Mark;
        return (mark, new A2aStreamFollower(start.Task, mark, awaiting: false, start.WaitSeconds, clock, milestones, composer));
    }

    private async Task WorkingAsync(A2aPushWatchStart start, IReadOnlyList<A2aPushDelivery> webhooks, HashSet<string> told, CancellationToken ct)
    {
        var working = new A2aStatusUpdatePayload(new A2aStatusUpdate(start.Task, start.Task, new A2aTaskStatus(A2aTaskStates.Working)));
        foreach (var webhook in webhooks.Where(w => told.Add(w.ConfigId)))
            await poster.PostAsync(start.Task, webhook, working, start.TimeoutSeconds, ct);
    }

    private async Task SettledAsync(
        A2aPushWatchStart start, TalkMark? followed, TalkView view, IReadOnlyList<A2aPushDelivery> webhooks, CancellationToken ct)
    {
        var task = view.Open ? await TaskAsync(start, followed, view, ct) : new A2aTask(start.Task, start.Task, Closed(start.Task));
        foreach (var webhook in webhooks) await poster.PostAsync(start.Task, webhook, new A2aTaskPayload(task), start.TimeoutSeconds, ct);
    }

    // The task as GetTask builds it against the send's mark; the filed work left out when it cannot be read now.
    private async Task<A2aTask> TaskAsync(A2aPushWatchStart start, TalkMark? followed, TalkView view, CancellationToken ct)
    {
        var mark = followed is { } sent ? sent with { WasOpen = true } : null;
        try
        {
            return await tasks.TaskAsync(start.Task, view, mark, null, withArtifacts: true, start.Authorization, ct);
        }
        catch (Exception unread) when (A2aMessageSender.IsUnread(unread))
        {
            return await tasks.TaskAsync(start.Task, view, mark, null, withArtifacts: false, start.Authorization, ct);
        }
    }

    private async Task<TalkView?> ReadAsync(A2aPushWatchStart start, CancellationToken ct)
    {
        try
        {
            return await routes.ReadAsync(start.Task, start.Authorization, ct);
        }
        catch (TalkRouteRefusedException refused)
        {
            logger.LogWarning("The A2A push watch on task {Task} stopped: reading it was refused ({Status}, {Reason})",
                start.Task, refused.Answer.Status, Why(refused.Answer.Status));
        }
        catch (Exception unread) when (A2aMessageSender.IsUnread(unread))
        {
            logger.LogWarning("The A2A push watch on task {Task} stopped: it could not be read ({Error})", start.Task, unread.GetType().Name);
        }
        return null;
    }

    private static string Why(int status) => status switch
    {
        StatusCodes.Status401Unauthorized => "the caller's credential expired or was revoked",
        StatusCodes.Status403Forbidden => "the caller may no longer read it",
        _ => "the conversation route refused it",
    };

    // The follower's idle close is a WORKING update; a settled one is INPUT_REQUIRED or CANCELED.
    private static bool Idle(IReadOnlyList<A2aStreamEvent> events) =>
        events.Count > 0 && events[^1].Result is A2aStatusUpdatePayload { StatusUpdate.Status.State: A2aTaskStates.Working };

    private static A2aTaskStatus Closed(string task) =>
        ((A2aStatusUpdatePayload)A2aStreamUpdates.Closed(task).Result!).StatusUpdate.Status;
}
