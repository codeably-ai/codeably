namespace AgentSmith.Contracts.Models;

/// <summary>
/// 2026-12-06-d153d: what a front-desk turn answers — the thread's earlier exchange with the desk, oldest first, and the
/// message this turn is for. The earlier lines carry the desk's own question, so an answer to it lands in context.
/// </summary>
public sealed record FrontDeskExchange(IReadOnlyList<FrontDeskLine> Earlier, string Message);
