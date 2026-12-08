using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-07-77d3f: context for the PocBuildCheckout step — the poc- project the PoC conversation runs in.</summary>
public sealed record PocBuildCheckoutContext(PipelineContext Pipeline, ResolvedProject Project) : ICommandContext;
