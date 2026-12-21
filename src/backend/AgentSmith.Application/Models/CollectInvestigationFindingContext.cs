using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-20-7534h: context for the CollectInvestigationFinding step — the run's pipeline, which holds the master's
/// answer.</summary>
public sealed record CollectInvestigationFindingContext(PipelineContext Pipeline) : ICommandContext;
