namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-07-8c7f: the answer to a typed confirmation code — the outcome, the attempts left after a miss, and the
/// linked person's name or why no token could be issued.
/// </summary>
public sealed record ChatLinkCompletionResult(ChatLinkCompletionOutcome Outcome, int Remaining = 0, string? Detail = null)
{
    public static ChatLinkCompletionResult Voided { get; } = new(ChatLinkCompletionOutcome.Voided);
}
