namespace AgentSmith.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: one transcript turn as talk reads it — who said it and what. 2026-12-07-b471b: and whether
/// the framework said it (a notice or a filing line) rather than a turn replying.</summary>
internal sealed record TalkTurn(bool IsAssistant, string Text, bool Framework = false);
