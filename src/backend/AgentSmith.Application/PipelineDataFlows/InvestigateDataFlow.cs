using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-20-7534h: the investigate run — permissive; it reads the conversation's seeds and its checkout.</summary>
public sealed class InvestigateDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.InvestigateName;
}
