namespace AgentSmith.Server.Models;

/// <summary>2026-12-11-470dc: one step of a running design turn as a reader of the view sees it — the kind ("tool", "model",
/// "revising", "thinking", "waiting"), the tool or model with a sub-agent's name before " › ", its detail, and its seq.</summary>
public sealed record TurnStep(string Kind, string? Name, string? Detail, int Seq);
