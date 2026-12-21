using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Builders;

/// <summary>2026-11-23-933dd: the target the PocTargetInstall step writes the build pipeline for. 2026-12-21-0b32: and
/// whether it adopts codeably's guarded chart.</summary>
public sealed class PocTargetInstallContextBuilder : IContextBuilder
{
    public ICommandContext Build(PipelineCommand command, ResolvedProject project, PipelineContext pipeline) =>
        new PocTargetInstallContext(pipeline,
            pipeline.TryGet<object>(ContextKeys.PocTargetName, out var target) && !string.IsNullOrWhiteSpace(target?.ToString())
                ? target.ToString() : null,
            pipeline.TryGet<object>(ContextKeys.PocTargetAdopt, out var adopt) && string.Equals(adopt?.ToString(), "True", StringComparison.OrdinalIgnoreCase));
}
