namespace AgentSmith.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: one transcript turn as talk reads it — who said it and what.</summary>
internal sealed record TalkTurn(bool IsAssistant, string Text);
