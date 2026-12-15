namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: what talk needs of a conversation's view — its transcript, whether a turn computes, the question a
/// turn is blocked on, the draft awaiting a decision with its open questions, and the projects a new one may open on;
/// 2026-12-11-470db: and which surface leads it; 2026-12-11-470dc: the running turn's steps and how long it computed;
/// 2026-12-15-4d80a: and the session's id and last activity, which A2A's CancelTask and ListTasks read.
/// </summary>
internal sealed record TalkView(
    bool Open,
    IReadOnlyList<TalkTurn> Transcript,
    bool Computing,
    string? Asked,
    string? AskedId,
    string? ProposalId,
    IReadOnlyList<string> OpenQuestions,
    IReadOnlyList<string> Projects,
    string? LedBy = null,
    IReadOnlyList<Models.TurnStep>? Steps = null,
    int ElapsedSeconds = 0,
    string? SessionId = null,
    DateTimeOffset? LastActivityAt = null)
{
    /// <summary>2026-12-11-470db: the page leads the conversation — it took it over, or wrote in it last — so talk writes
    /// nothing into it.</summary>
    public bool LedByPage => LedBy == Services.SpecDialog.DialogWriterClaims.Person;

    /// <summary>Whether the message has its answer: a new question, a closed conversation, a line the framework said
    /// since the message (a refusal, a failure, a filing — 2026-12-07-b471b), or, once no turn computes here, anything
    /// codeably said since the message (with none sent, since the caller's last one). Speaking is required even when
    /// nothing computes: whether a turn computes is known only to the replica that runs it.</summary>
    public bool Settled(TalkMark? sent) =>
        Asking(sent) is not null || Closed(sent) || Since(sent).Any(t => t.Framework) || (!Computing && Replies(sent).Count > 0);

    /// <summary>2026-12-07-b471b: the conversation was open when the message was sent (a call with none sent continues
    /// one it found open) and is not now, so no turn runs for it.</summary>
    public bool Closed(TalkMark? sent) => !Open && (sent?.WasOpen ?? true);

    /// <summary>The question the turn is blocked on, unless it is the one the message just answered.</summary>
    public string? Asking(TalkMark? sent) => sent is null || AskedId != sent.AskedBefore ? Asked : null;

    /// <summary>What codeably said since the message; with none sent, since the caller's last message.</summary>
    public IReadOnlyList<string> Replies(TalkMark? sent) => [.. Since(sent).Select(t => t.Text)];

    /// <summary>Where a message sent now lands.</summary>
    public TalkMark Mark() => new(Transcript.Count, AskedId, Open);

    private IEnumerable<TalkTurn> Since(TalkMark? sent) =>
        Transcript.Skip(sent?.SentAt ?? LastCallerTurn() + 1).Where(t => t.IsAssistant);

    private int LastCallerTurn()
    {
        for (var index = Transcript.Count - 1; index >= 0; index--)
            if (!Transcript[index].IsAssistant) return index;
        return -1;
    }
}
