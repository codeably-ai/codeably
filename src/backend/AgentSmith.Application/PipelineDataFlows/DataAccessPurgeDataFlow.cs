using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.PipelineDataFlows;

/// <summary>2026-12-20-7534f: the data-access-purge run — permissive; it reads the server's seeds only.</summary>
public sealed class DataAccessPurgeDataFlow : PermissiveStepDataFlow
{
    public override string PresetName => PipelinePresets.DataAccessPurgeName;
}
