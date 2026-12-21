namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>2026-12-20-7534d: a delegated grant works (<see cref="Live"/>) or the authority refused its refresh token
/// (<see cref="Expired"/>), which only a new Connect replaces.</summary>
public static class DelegatedGrantStates
{
    public const string Live = "live";
    public const string Expired = "expired";
}
