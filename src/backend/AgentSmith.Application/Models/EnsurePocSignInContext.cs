using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-20-7534a: context for the EnsurePocSignIn step — the poc- project and the run's seeds.</summary>
public sealed record EnsurePocSignInContext(PipelineContext Pipeline, ResolvedProject Project, PocSeeds Seeds) : ICommandContext;
