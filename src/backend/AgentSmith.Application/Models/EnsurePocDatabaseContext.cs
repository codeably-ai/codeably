using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-07-77d3b: context for the EnsurePocDatabase step — the poc- project and the run's seeds.</summary>
public sealed record EnsurePocDatabaseContext(PipelineContext Pipeline, ResolvedProject Project, PocSeeds Seeds) : ICommandContext;
