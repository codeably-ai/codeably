using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-07-77d3f: a PoC conversation's turn — permissive, like the spec-dialog turn it mirrors.</summary>
public sealed class PocBuildDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.PocBuildName;
}
