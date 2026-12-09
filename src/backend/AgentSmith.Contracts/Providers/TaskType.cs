namespace AgentSmith.Contracts.Providers;

/// <summary>
/// Categorizes agent tasks for model routing.
/// Different task types can be assigned to different models (e.g. Haiku for Scout, Sonnet for Primary).
/// </summary>
public enum TaskType
{
    Scout,
    Primary,
    Planning,
    Reasoning,
    Summarization,
    ContextGeneration,
    CodeMapGeneration,

    /// <summary>2026-12-09-d143a: the design partner's spec-dialog turn, which writes specs; unset it follows primary.</summary>
    SpecWriting
}
