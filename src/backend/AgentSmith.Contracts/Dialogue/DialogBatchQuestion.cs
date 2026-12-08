namespace AgentSmith.Contracts.Dialogue;

/// <summary>
/// 2026-12-07-77d3d: one question of a batch an ask_human call puts together — its text, its choices when it offers
/// any, and the recommended one. A question without choices is answered in words.
/// </summary>
public sealed record DialogBatchQuestion(string Text, IReadOnlyList<DialogChoice>? Choices = null, int? RecommendedIndex = null);
