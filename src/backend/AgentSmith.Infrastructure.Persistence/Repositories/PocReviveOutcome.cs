namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>2026-12-15-1de8b: what reviving a refused Poc row came to.</summary>
public enum PocReviveOutcome
{
    Revived,

    /// <summary>The row was no longer refused when the update ran; nothing changed.</summary>
    NotRefused,

    /// <summary>The owner's live PoCs on the target would pass the per-person limit; the revive was rolled back.</summary>
    OverLimit,
}
