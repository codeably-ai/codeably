namespace AgentSmith.Infrastructure.Persistence.Entities;

/// <summary>2026-12-20-7534e: a PoC's privacy confirmation, beside the rest of <see cref="Poc"/>.</summary>
public sealed partial class Poc
{
    /// <summary>The privacy notice a maker last confirmed — a PocPrivacyConfirmation as JSON (the audience's member keys and
    /// each technical connection's disclosure fingerprint); null when none was confirmed.</summary>
    public string? PrivacyConfirmation { get; set; }
}
