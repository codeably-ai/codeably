using System.Text;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: talk's answer as plain text — what codeably said (or the question it asks), the conversation id,
/// and the offered draft's proposal id with its open questions. Nothing of the page's state besides.
/// </summary>
internal sealed class TalkAnswer
{
    internal const string WaitKey = "dialogue.mcp_talk_wait_seconds";

    public string Of(string conversation, TalkView view, TalkMark? sent)
    {
        var text = new StringBuilder();
        if (view.Asking(sent) is { } asked) text.Append("codeably asks: ").Append(asked);
        else if (view.Replies(sent) is { Count: > 0 } replies) text.AppendJoin("\n\n", replies);
        text.Append("\n\nconversation: ").Append(conversation);
        if (view.ProposalId is { } proposal)
            text.Append("\nproposal: ").Append(proposal).Append(" (decide approves it, which files it, or rejects it)");
        if (view.OpenQuestions.Count > 0)
            text.Append("\nopen questions:").AppendJoin("", view.OpenQuestions.Select(q => $"\n- {q}"));
        return text.ToString();
    }

    /// <summary>Past the wait, in an open conversation where nothing has answered the message yet. 2026-12-11-470dc: with
    /// what the turn did since the caller's cursor, how long it has computed, and the cursor to pass back as since.</summary>
    public string StillRunning(string conversation, int waitSeconds, Models.TurnMilestones done, int elapsedSeconds)
    {
        var text = new StringBuilder($"No reply yet: the turn is still running. talk waited {waitSeconds} seconds ({WaitKey}), so that it answers "
            + "within a common MCP client's tool-call timeout; a turn can take a few minutes. Call talk again with "
            + $"conversation \"{conversation}\" alone, no message, for the reply; add since {done.Cursor} to hear only what is new.");
        if (elapsedSeconds > 0) text.Append($"\n\nThe turn has worked for {elapsedSeconds} seconds.");
        if (!done.IsEmpty) text.Append(done.Earlier > 0 ? $"\nWhat it did ({done.Earlier} earlier not listed):" : "\nWhat it did:")
            .AppendJoin("", done.Lines.Select(line => $"\n- {line}"))
            .Append(done.Tally is { } tally ? $"\n- {tally}" : string.Empty);
        return text.Append($"\n\nsince: {done.Cursor}\nconversation: {conversation}").ToString();
    }

    /// <summary>2026-12-07-b471b: the conversation was open and is not any more — closed, deleted or continued under
    /// another id — so no turn runs for the message.</summary>
    public string Closed(string conversation) =>
        $"Conversation {conversation} is not open any more, so no turn runs for this message: it was closed, deleted or "
        + "continued under another id. Open a new conversation with a project and a message."
        + $"\n\nconversation: {conversation}";

    /// <summary>2026-12-11-470db: the page leads the conversation — a person took it over in the dashboard, or wrote in it
    /// last — so talk writes nothing into it and no turn runs for this call.</summary>
    public string TakenOver(string conversation) =>
        $"Conversation {conversation} was taken over in the dashboard: a person leads it there now, so no turn runs for "
        + "this call. To go on over talk, open a new conversation with a project and a message."
        + $"\n\nconversation: {conversation}";

    /// <summary>2026-12-07-b471b: a first call whose conversation the wait never saw open, so no turn runs in it yet.</summary>
    public string NotOpenYet(string conversation, int waitSeconds) =>
        $"Conversation {conversation} has not opened yet, so no turn runs in it so far. talk waited {waitSeconds} seconds "
        + $"({WaitKey}). Call talk again with conversation \"{conversation}\" alone: it answers the reply once the "
        + "conversation opened, or that there is no open conversation when it was refused."
        + $"\n\nconversation: {conversation}";
}
