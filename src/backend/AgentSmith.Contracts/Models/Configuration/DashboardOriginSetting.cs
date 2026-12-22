using AgentSmith.Contracts.Naming;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-12-21-4b12: CODEABLY_DASHBOARD_ORIGIN as this process holds it — the comma-separated dashboard origins the
/// CORS policy allows, and the fallback of an empty dialogue.dashboard_url. Null when the variable is unset.</summary>
public sealed record DashboardOriginSetting(string? Value)
{
    public const string Variable = "CODEABLY_DASHBOARD_ORIGIN";

    public static DashboardOriginSetting FromEnvironment() => new(ProductVariables.Get(Variable));
}
