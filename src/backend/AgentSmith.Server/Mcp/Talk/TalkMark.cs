namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: where the caller's message landed — the transcript length before it was sent and the question the
/// turn was blocked on then. The route answers before its dispatch has stored the message or taken that question, so a
/// read right after the send still shows the old question; only a different one is the turn asking again.
/// 2026-12-07-b471b: and whether the conversation was open then — one that was and no longer is runs no turn for it.
/// </summary>
internal sealed record TalkMark(int SentAt, string? AskedBefore, bool WasOpen);
