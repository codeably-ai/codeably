namespace AgentSmith.Contracts.Dialogue;

/// <summary>2026-12-20-7534h: the design turn an investigation would be asked from — its project, its conversation and its
/// poster, with the runs.control the poster held when the message was sent (no principal exists when the run ends).</summary>
public sealed record InvestigationTurn(string Project, string Conversation, string PosterId, string? PosterName, bool MayStartRuns);
