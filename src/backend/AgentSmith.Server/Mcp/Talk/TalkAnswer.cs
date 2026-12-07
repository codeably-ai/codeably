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

    /// <summary>Past the wait: the turn is still running, or ended without a word talk can read.</summary>
    public string StillRunning(string conversation, int waitSeconds) =>
        $"No reply yet: the turn is still running. talk waited {waitSeconds} seconds ({WaitKey}), so that it answers "
        + "within a common MCP client's tool-call timeout; a turn can take a few minutes. Call talk again with "
        + $"conversation \"{conversation}\" alone, no message, for the reply.\n\nconversation: {conversation}";
}
