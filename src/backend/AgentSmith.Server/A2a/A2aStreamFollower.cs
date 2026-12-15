using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80b: one stream's state over the conversation reads it is fed, one per poll. Following a turn it sends a
/// WORKING update per new milestone line and, once the turn settles against the mark (<see cref="TalkView.Settled"/>),
/// the settled status GetTask would build — INPUT_REQUIRED, or CANCELED when the page leads; a conversation closed or
/// deleted is CANCELED too. Awaiting (a subscription on an INPUT_REQUIRED task) it waits for the transcript to grow, then
/// follows that turn. No change for the wait closes it — following, with a WORKING update saying to resubscribe;
/// awaiting, with none. A poll that sends nothing for the keepalive interval sends a keepalive.
/// </summary>
internal sealed class A2aStreamFollower(
    string id, TalkMark? mark, bool awaiting, int waitSeconds, IA2aStreamClock clock, TurnMilestoneReader milestones,
    A2aTaskComposer composer)
{
    private static readonly TimeSpan KeepaliveEvery = TimeSpan.FromSeconds(15); // not a limit: how often a silent stream says it lives, not how long it may

    private TalkMark? _mark = mark;
    private TalkMark? _awaiting = awaiting ? mark : null;
    private int _cursor;
    private long _changed = clock.Now;
    private long _sent = clock.Now;
    private object? _print;

    public bool Done { get; private set; }

    public IReadOnlyList<A2aStreamEvent> Next(TalkView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        var events = new List<A2aStreamEvent>();
        var following = _awaiting is not { } from || Resumed(view, from, events);
        if (following && !Done) Follow(view, events);
        return Pace(view, events, following ? A2aStreamUpdates.Idle(id, waitSeconds, view.Open) : null);
    }

    // The transcript grew past the mark: the caller's message landed, and its turn is followed against that mark.
    private bool Resumed(TalkView view, TalkMark from, List<A2aStreamEvent> events)
    {
        if (view.LedByPage || view.Closed(from)) return Settle(view, from, events);
        if (view.Transcript.Count <= from.SentAt) return false;
        (_awaiting, _mark, _cursor) = (null, from, 0);
        if (!view.Settled(from)) events.Add(A2aStreamUpdates.Working(id));
        return true;
    }

    private void Follow(TalkView view, List<A2aStreamEvent> events)
    {
        if (view.LedByPage || view.Closed(_mark))
        {
            Settle(view, _mark, events);
            return;
        }
        if (view.Open && _mark is { WasOpen: false } opening) _mark = opening with { WasOpen = true };
        var done = milestones.Read(view.Steps ?? [], _cursor);
        _cursor = done.Cursor;
        events.AddRange(A2aStreamUpdates.Milestones(id, done));
        if (view.Open && view.Settled(_mark)) Settle(view, _mark, events);
    }

    private bool Settle(TalkView view, TalkMark? at, List<A2aStreamEvent> events)
    {
        events.Add(view.Open ? A2aStreamEvent.Of(id, composer.Of(id, view, at, 0, null).Status) : A2aStreamUpdates.Closed(id));
        Done = true;
        return false;
    }

    private IReadOnlyList<A2aStreamEvent> Pace(TalkView view, List<A2aStreamEvent> events, A2aStreamEvent? idle)
    {
        if (Done) return events;
        var print = (view.Open, view.Transcript.Count, view.Steps?.Count ?? 0, view.Computing, view.AskedId, view.LedBy);
        if (events.Count > 0 || !Equals(print, _print)) _changed = clock.Now;
        else if (clock.Since(_changed) >= TimeSpan.FromSeconds(waitSeconds))
        {
            Done = true;
            if (idle is not null) events.Add(idle);
            return events;
        }
        _print = print;
        if (events.Count == 0 && clock.Since(_sent) >= KeepaliveEvery) events.Add(A2aStreamEvent.Keepalive);
        if (events.Count > 0) _sent = clock.Now;
        return events;
    }
}
