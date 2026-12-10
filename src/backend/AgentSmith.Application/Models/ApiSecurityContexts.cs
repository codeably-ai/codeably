using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

public sealed record LoadSwaggerContext(
    PipelineContext Pipeline) : ICommandContext;

public sealed record SpawnNucleiContext(
    PipelineContext Pipeline) : ICommandContext;

public sealed record SpawnSpectralContext(
    PipelineContext Pipeline) : ICommandContext;

public sealed record SpawnZapContext(
    PipelineContext Pipeline) : ICommandContext;

public sealed record SessionSetupContext(
    PipelineContext Pipeline) : ICommandContext;

public sealed record ApiSecuritySkillRoundContext(
    string SkillName,
    int Round,
    AgentConfig AgentConfig,
    PipelineContext Pipeline) : ICommandContext;

/// <summary>2026-12-10-0e50c: the anonymous-access probe over the secured read operations.</summary>
public sealed record AuthEnforcementProbeContext(
    PipelineContext Pipeline) : ICommandContext;
