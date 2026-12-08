using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-06-d153d: the chat front desk's turn — permissive, like the admin turn; its keys are the server's seeds.</summary>
public sealed class FrontDeskTurnDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.FrontDeskTurnName;
}
