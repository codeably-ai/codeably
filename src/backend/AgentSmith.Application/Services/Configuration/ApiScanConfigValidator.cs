using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Configuration;

/// <summary>2026-12-10-0e50c: the api_scan block at validation — each problem a Blocking finding naming its field, the
/// one rule <see cref="ApiScanConfig.Problems"/> states.</summary>
public static class ApiScanConfigValidator
{
    public static IEnumerable<StartupFinding> Findings(AgentSmithConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return config.ApiScan.Problems().Select(problem => new StartupFinding(
            StartupSubsystems.Configuration, StartupFindingSeverity.Blocking, problem, Field: "api_scan"));
    }
}
