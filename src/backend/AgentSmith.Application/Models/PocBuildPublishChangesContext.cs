using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-07-77d3f: context for the PocBuildPublishChanges step — the turn the runner seeded.</summary>
public sealed record PocBuildPublishChangesContext(PipelineContext Pipeline) : ICommandContext;
