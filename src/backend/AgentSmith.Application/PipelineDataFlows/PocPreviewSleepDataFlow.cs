using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-07-77d3e: the poc-preview-sleep run — permissive; it reads the sleeper's seeds only.</summary>
public sealed class PocPreviewSleepDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.PocPreviewSleepName;
}
