namespace AgentSmith.Contracts.Pocs;

/// <summary>
/// 2026-12-20-7534e: what a maker confirmed the PoC's privacy notice for — the audience's member keys and each technical
/// connection's disclosure fingerprint by name — and who confirmed it when (UTC ticks). Stored on the PoC as JSON.
/// </summary>
public sealed record PocPrivacyConfirmation(
    IReadOnlyList<string> Audience, IReadOnlyDictionary<string, string> Connections, string By, long AtTicks);
