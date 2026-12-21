namespace AgentSmith.Server.Contracts;

/// <summary>2026-12-20-7534e: which of these subs some PoC lists as a viewer — a viewer is nobody a maker or an admin picks
/// from, so the maker candidates leave out who is only a viewer.</summary>
internal interface IPocViewerPrincipals
{
    Task<IReadOnlySet<string>> AmongAsync(IReadOnlyCollection<string> principals, CancellationToken ct);
}
