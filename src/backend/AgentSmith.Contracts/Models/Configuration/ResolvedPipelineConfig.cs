namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// Merged view of a project + pipeline override. All fields are populated from
/// the project's base or the pipeline's override; <see cref="Agent"/> and
/// <see cref="SkillsPath"/> are non-null after resolution. 2026-12-20-7534c: <see cref="AgentName"/> is the catalog id the
/// agent came from — the pipeline entry's agent, else the project's; null when neither names one.
/// </summary>
public sealed record ResolvedPipelineConfig(
    string PipelineName,
    AgentConfig Agent,
    string SkillsPath,
    string? CodingPrinciplesPath,
    string? AgentName = null);
