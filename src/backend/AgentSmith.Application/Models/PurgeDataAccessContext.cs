using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-20-7534f: context for the PurgeDataAccess step — the installation run's pipeline, for its run id.</summary>
public sealed record PurgeDataAccessContext(PipelineContext Pipeline) : ICommandContext;
