namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-06-d153e: a run on a ticket a chat-linked conversation follows, not yet bound to any thread — what the
/// follower's pass may bind to the thread that shows the conversation.
/// </summary>
public sealed record ChatRunCandidate(string RunId, string Project, string TicketId, DateTimeOffset StartedAt);
