using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-10-0e50b: context for the PocLiveCheck step — the poc- project and the run's seeds.</summary>
public sealed record PocLiveCheckContext(PipelineContext Pipeline, ResolvedProject Project, PocSeeds Seeds) : ICommandContext;
