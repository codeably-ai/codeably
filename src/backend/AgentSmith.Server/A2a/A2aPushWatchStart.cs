using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80c: what a push watch follows — the task, the caller whose webhooks it posts to and whose Authorization
/// its reads go out with, so a webhook is never posted to past its registrant's own access, the mark of
/// the send that started it (none: the turn the conversation is in now, as a Create on a WORKING task), how long it may
/// see no change (dialogue.a2a_wait_seconds) and how long one POST may take (dialogue.a2a_push_timeout_seconds).
/// </summary>
internal sealed record A2aPushWatchStart(
    string Task, string Registrant, string? Authorization, TalkMark? Mark, int WaitSeconds, int TimeoutSeconds)
{
    /// <summary>One watch per task and registrant on a replica.</summary>
    public string Key => $"{Task}\n{Registrant}";

    /// <summary>The registrant's webhooks on the conversation the read shows; none without a session.</summary>
    public Services.A2a.A2aPushOwner? OwnerOn(TalkView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        return view.SessionId is { } session ? new(Task, session, Registrant) : null;
    }

    public static A2aPushWatchStart Of(string task, TalkMark? mark, A2aCall call)
    {
        ArgumentNullException.ThrowIfNull(call);
        return new(task, call.Registrant, call.Authorization, mark, call.Settings.A2aWaitSeconds, call.Settings.A2aPushTimeoutSeconds);
    }
}
