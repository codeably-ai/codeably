using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-20-7534i: context for the DeployWatchChanges step — the run's pipeline with its seeds and its clone.</summary>
public sealed record DeployWatchChangesContext(PipelineContext Pipeline) : ICommandContext;

/// <summary>2026-12-20-7534i: context for the CollectDeployWatchFinding step — the run's pipeline, which holds the answer.</summary>
public sealed record CollectDeployWatchFindingContext(PipelineContext Pipeline) : ICommandContext;
