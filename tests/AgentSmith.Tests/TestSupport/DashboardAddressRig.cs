using AgentSmith.Application.Services.Dialogue;
using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Tests.TestSupport;

/// <summary>2026-12-21-4b12: a <see cref="DashboardAddress"/> over a given CODEABLY_DASHBOARD_ORIGIN, never the process's.</summary>
internal static class DashboardAddressRig
{
    /// <summary>No CODEABLY_DASHBOARD_ORIGIN: the address is dialogue.dashboard_url alone.</summary>
    public static DashboardAddress None => new(new DashboardOriginSetting(null));

    public static DashboardAddress With(string? origins) => new(new DashboardOriginSetting(origins));
}
