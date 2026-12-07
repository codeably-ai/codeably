namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: what talk needs of a conversation's view — its transcript, whether a turn computes, the question a
/// turn is blocked on, the draft awaiting a decision with its open questions, and the projects a new one may open on.
/// </summary>
internal sealed record TalkView(
    bool Open,
    IReadOnlyList<TalkTurn> Transcript,
    bool Computing,
    string? Asked,
    string? AskedId,
    string? ProposalId,
    IReadOnlyList<string> OpenQuestions,
    IReadOnlyList<string> Projects)
{
    /// <summary>Whether the turn has answered: it asks a new question, or no turn computes here and codeably has spoken
    /// since the message (with none sent, since the caller's last one). Speaking is required even when nothing computes:
    /// whether a turn computes is known only to the replica that runs it.</summary>
    public bool Settled(TalkMark? sent) => Asking(sent) is not null || (!Computing && Replies(sent).Count > 0);

    /// <summary>The question the turn is blocked on, unless it is the one the message just answered.</summary>
    public string? Asking(TalkMark? sent) => sent is null || AskedId != sent.AskedBefore ? Asked : null;

    /// <summary>What codeably said since the message; with none sent, since the caller's last message.</summary>
    public IReadOnlyList<string> Replies(TalkMark? sent) =>
        [.. Transcript.Skip(sent?.SentAt ?? LastCallerTurn() + 1).Where(t => t.IsAssistant).Select(t => t.Text)];

    /// <summary>Where a message sent now lands.</summary>
    public TalkMark Mark() => new(Transcript.Count, AskedId);

    private int LastCallerTurn()
    {
        for (var index = Transcript.Count - 1; index >= 0; index--)
            if (!Transcript[index].IsAssistant) return index;
        return -1;
    }
}
