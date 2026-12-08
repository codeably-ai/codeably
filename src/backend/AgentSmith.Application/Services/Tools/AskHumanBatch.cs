using AgentSmith.Contracts.Dialogue;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// 2026-12-07-77d3d: ask_human's questions asked together. One card on Work it out shows them and one message answers
/// them, so the batch is bounded by what that card keeps readable — dialogue.question_batch_max.
/// </summary>
public static class AskHumanBatch
{
    public const string MaxKey = "dialogue.question_batch_max";

    /// <summary>The refusal of a batch over the bound, naming the value, the reason and the key; null when it fits.</summary>
    public static string? Refusal(IReadOnlyList<AskHumanQuestion>? questions, int max) =>
        questions is { Count: > 0 } && questions.Count > max
            ? $"Error: {questions.Count} questions in one ask_human call; at most {max} are asked together, so one card "
              + $"stays readable ({MaxKey}). Ask the {max} that matter most now and the rest after the answers."
            : null;

    /// <summary>The batch as the transport carries it; null for a single question.</summary>
    public static IReadOnlyList<DialogBatchQuestion>? Of(IReadOnlyList<AskHumanQuestion>? questions) =>
        questions is { Count: > 0 }
            ? questions.Select(q => new DialogBatchQuestion(q.question, Choices(q.choices), q.recommended_index)).ToList()
            : null;

    /// <summary>The choices as the transport carries them; null when there are none.</summary>
    public static IReadOnlyList<DialogChoice>? Choices(IReadOnlyList<HumanToolHost.AskHumanChoice>? choices) =>
        choices is { Count: > 0 } ? choices.Select(c => new DialogChoice(c.label, c.description)).ToList() : null;
}
