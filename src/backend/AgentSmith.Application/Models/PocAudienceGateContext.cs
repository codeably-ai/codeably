using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-20-7534e: context for the PocAudienceGate step — the poc- project and the run's seeds.</summary>
public sealed record PocAudienceGateContext(PipelineContext Pipeline, ResolvedProject Project, PocSeeds Seeds) : ICommandContext;
