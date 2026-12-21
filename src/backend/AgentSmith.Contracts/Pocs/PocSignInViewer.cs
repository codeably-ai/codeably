namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-12-20-7534a: the person a PoC's sign-in asks about — the token's sub (<see cref="Principal"/>), the
/// installation's name claim and the claim pocs.audience.email_claim names; null when the token carries none.</summary>
public sealed record PocSignInViewer(long PocId, string Principal, string Name, string? Email);
