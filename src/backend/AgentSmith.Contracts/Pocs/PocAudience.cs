namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-20-7534e: a PoC's audience as the frame and the privacy notice are checked — its title and sign-in mode, every
/// maker and viewer (<see cref="Members"/>), and the privacy confirmation it holds, null when none was given.
/// </summary>
public sealed record PocAudience(
    long PocId, string Title, string Mode, IReadOnlyList<PocAudienceMember> Members, PocPrivacyConfirmation? Confirmed);
