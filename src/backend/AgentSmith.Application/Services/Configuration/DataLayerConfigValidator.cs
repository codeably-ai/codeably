using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>2026-12-20-7534c: the data_layer block at validation — each problem a Blocking finding naming its field, the
/// one rule <see cref="DataLayerConfig.Problems"/> states.</summary>
public static class DataLayerConfigValidator
{
    public static IEnumerable<StartupFinding> Findings(AgentSmithConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.DataLayer.Problems().Select(problem => new StartupFinding(
            StartupSubsystems.Configuration, StartupFindingSeverity.Blocking, problem, Field: DataLayerConfig.Key));
    }
}
