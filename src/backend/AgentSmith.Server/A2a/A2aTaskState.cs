using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a conversation's task state, read from its view on every call. SUBMITTED until it opens; CANCELED
/// once the page leads it; INPUT_REQUIRED once it waits for its counterpart — a reply, a question, an offered draft or a
/// framework line since the caller's last message (an offered draft comes with the turn's reply); WORKING otherwise. With a mark (a SendMessage's), only what answered that message counts, never an
/// earlier reply; without one (GetTask, ListTasks), what answered the caller's last message.
/// </summary>
internal static class A2aTaskState
{
    public static string Of(TalkView view, TalkMark? sent)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (!view.Open) return A2aTaskStates.Submitted;
        if (view.LedByPage) return A2aTaskStates.Canceled;
        return view.Settled(sent) ? A2aTaskStates.InputRequired : A2aTaskStates.Working;
    }
}
