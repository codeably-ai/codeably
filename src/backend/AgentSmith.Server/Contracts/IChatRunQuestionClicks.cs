using AgentSmith.Server.Models;

namespace AgentSmith.Server.Contracts;

/// <summary>
/// 2026-12-06-d153e: a click on a run question's button in a chat thread, answered through the answer tool as the
/// linked person who clicked — so the dashboard route's permission, series and secret checks hold.
/// </summary>
public interface IChatRunQuestionClicks
{
    Task<ChatRunClickOutcome> ClickAsync(ChatThreadClick click, string? comment, CancellationToken ct);
}
