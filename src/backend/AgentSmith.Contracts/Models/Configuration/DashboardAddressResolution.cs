namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-12-21-4b12: the dashboard address in effect, without a trailing slash, and where it comes from
/// (<see cref="DashboardAddressSources"/>); null with <paramref name="Missing"/> saying why when there is none.</summary>
public sealed record DashboardAddressResolution(string? Address, string Source, string? Missing);
