namespace AgentSmith.Server.Models.ConfigOverview;

/// <summary>2026-12-06-6e96a: one catalog secret — whether a value is set (in the environment or stored) and when it was stored.</summary>
public sealed record SecretOverviewView(string Name, bool Set, DateTimeOffset? SetAt);
