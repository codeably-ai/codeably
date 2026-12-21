using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-20-7534i: the deploy-watch run — permissive; it reads the deploy follow's seeds and its checkout.</summary>
public sealed class DeployWatchDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.DeployWatchName;
}
