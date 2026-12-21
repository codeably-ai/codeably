namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: the privacy notice as the Audience panel shows it — the text in English and German with the connections
/// and the audience filled in, whether the PoC needs it confirmed (it shows a technical connection's data), the token the
/// confirm route expects back, who confirmed it last and when, and why it is not current, null when it is.
/// </summary>
internal sealed record PocPrivacyNoticeView(
    string En, string De, bool Needed, string Token, string? ConfirmedBy, DateTimeOffset? ConfirmedAt, string? Refusal);
