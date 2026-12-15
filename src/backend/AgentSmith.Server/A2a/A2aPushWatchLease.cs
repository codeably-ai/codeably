using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: a running watch's hold on its (task, registrant) slot. A send that joins it moves its mark to the
/// send's own, so the watch settles against the newest message rather than an earlier one's turn; the watch gives the
/// slot up only for the mark it followed to the end — a join in between keeps it following. <see cref="Previous"/> is the
/// watch before it on the same slot: this one starts once that one's settled POSTs are out, so they arrive in order.
/// All of it under the registry's lock.
/// </summary>
internal sealed class A2aPushWatchLease(object gate, TalkMark? mark, Task previous, Action remove)
{
    private TalkMark? _mark = mark;
    private bool _released;

    public Task Previous => previous;

    public TalkMark? Mark
    {
        get { lock (gate) return _mark; }
    }

    /// <summary>Joins the watch, moving it to <paramref name="mark"/> (none keeps its own); false once it let go.</summary>
    public bool Join(TalkMark? mark)
    {
        lock (gate)
        {
            if (_released) return false;
            if (mark is not null) _mark = mark;
            return true;
        }
    }

    /// <summary>Lets go when nobody joined since <paramref name="followed"/> was read; false keeps the watch running.</summary>
    public bool TryRelease(TalkMark? followed)
    {
        lock (gate)
        {
            if (!ReferenceEquals(_mark, followed)) return false;
            Release();
            return true;
        }
    }

    /// <summary>Lets go whatever was joined: the watch ended without settling.</summary>
    public void Release()
    {
        lock (gate)
        {
            if (_released) return;
            _released = true;
            remove();
        }
    }
}
