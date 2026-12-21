namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-20-7534e: a PoC's audience, read for the PocAudienceGate step and the admission; null when the PoC does
/// not exist.</summary>
public interface IPocAudienceStore
{
    Task<PocAudience?> ReadAsync(long pocId, CancellationToken ct);
}
