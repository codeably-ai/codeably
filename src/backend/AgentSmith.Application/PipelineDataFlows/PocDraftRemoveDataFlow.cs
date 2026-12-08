using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-07-77d3f: an expired draft's removal — permissive; it reads the lifetime pass's seeds only.</summary>
public sealed class PocDraftRemoveDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.PocDraftRemoveName;
}
