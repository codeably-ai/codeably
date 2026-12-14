using System.Text.Json.Serialization;

namespace AgentSmith.Contracts.Dialogue;

public sealed record DialogQuestion(
    string QuestionId,
    QuestionType Type,
    string Text,
    string? Context,
    IReadOnlyList<DialogChoice>? Choices,
    string? DefaultAnswer,
    TimeSpan Timeout,
    int? RecommendedIndex = null)
{
    /// <summary>2026-11-23-31dch: who can answer the questions this one carries (<see cref="AgentSmith.Domain.Models.QuestionAnswerers"/>),
    /// distinct, in the order asked; null on a question stored before the field existed, which is the target's.</summary>
    public IReadOnlyList<string>? Answerers { get; init; }

    /// <summary>2026-11-30-9f35d: the project secret the question asks for; its only answer is the fixed text SecretAnswer
    /// gives once the project holds it. Null for any other question.</summary>
    public string? SecretName { get; init; }

    /// <summary>2026-12-14-666cd: the PoC variable the question asks for (request_variable); its only answer is the fixed
    /// text PocVariableAnswer gives once the PoC holds it, set after the ask. Null for any other question.</summary>
    public DialogPocVariable? PocVariable { get; init; }

    /// <summary>2026-12-07-77d3d: the questions asked together and answered in one message; Text is then the line
    /// shown above them. Null for a single question.</summary>
    public IReadOnlyList<DialogBatchQuestion>? Batch { get; init; }

    /// <summary>The answerers, the target's when none was stored.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> AnswerersOrTarget =>
        Answerers is { Count: > 0 } named ? named : [AgentSmith.Domain.Models.QuestionAnswerers.Target];
}
