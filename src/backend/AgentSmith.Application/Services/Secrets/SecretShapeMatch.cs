namespace AgentSmith.Application.Services.Secrets;

/// <summary>2026-12-14-666ce: where a message holds a known secret shape — the shape and the value's span. Never logged.</summary>
public sealed record SecretShapeMatch(SecretShape Shape, int Index, int Length);
