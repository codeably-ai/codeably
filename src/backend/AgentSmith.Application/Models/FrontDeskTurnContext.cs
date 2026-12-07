using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-06-d153d: context for one chat front-desk turn — the installation project and the run's seeds.</summary>
public sealed record FrontDeskTurnContext(PipelineContext Pipeline, ResolvedProject Project) : ICommandContext;
