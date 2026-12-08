using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-07-77d3c: the poc-publish run reads the server's seeds only, as poc-deploy does.</summary>
public sealed class PocPublishDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.PocPublishName;
}
