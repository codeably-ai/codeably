namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-20-7534e: the technical connections assigned to a PoC with their frames — what its audience must stay inside and
/// what its privacy notice discloses. Until 2026-12-20-7534b (the connection catalogue) answers it, no PoC has one, so the
/// frame and the notice have nothing to enforce.
/// </summary>
public interface IPocConnectionFrames
{
    Task<IReadOnlyList<PocConnectionFrame>> TechnicalAsync(long pocId, CancellationToken ct);
}
