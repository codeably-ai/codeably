using System.ComponentModel;

namespace AgentSmith.Application.Services.Tools;

/// <summary>2026-12-07-77d3d: one question of an ask_human batch, as the model writes it.</summary>
public sealed record AskHumanQuestion(
    [property: Description("The question text.")] string question,
    [property: Description("Optional list of choices. Each entry is {label, description?}. Without choices the question is answered in words.")]
    IReadOnlyList<HumanToolHost.AskHumanChoice>? choices = null,
    [property: Description("Optional 0-based index into choices identifying the recommended option.")] int? recommended_index = null);
