using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-07-77d3e: the poc-preview-wake run — permissive; it reads the server's seeds only.</summary>
public sealed class PocPreviewWakeDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.PocPreviewWakeName;
}
