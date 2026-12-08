using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Models;

/// <summary>2026-12-07-77d3e: context for the PocPreviewSync step — the poc- project and the seeds the preview's wake or sleep
/// carries.</summary>
public sealed record PocPreviewSyncContext(PipelineContext Pipeline, ResolvedProject Project, PocSeeds Seeds) : ICommandContext;
