namespace AgentSmith.Contracts.Models;

/// <summary>2026-12-06-d153d: one line of a thread's front-desk exchange — who said it (person or desk), what, and the
/// chat user whose exchange it belongs to: the writer, or the person the desk answered.</summary>
public sealed record FrontDeskLine(bool FromPerson, string Text, string? With = null);
