namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-20-7534a: who a PoC's viewers are, from <c>pocs.audience</c>. The sign-in reads a viewer's email from the claim
/// <see cref="EmailClaim"/> names; empty reads the installation's name claim (auth.name_claim, as the role mapping keeps it),
/// which an Entra installation points at upn or preferred_username.
/// </summary>
public sealed class PocAudienceConfig
{
    public const string EmailClaimKey = "pocs.audience.email_claim";

    /// <summary>The token claim a viewer's email is read from; null or empty: the installation's name claim.</summary>
    public string? EmailClaim { get; set; }

    /// <summary>2026-12-20-7534e: the notice a maker confirms before a PoC showing a technical connection's data deploys.</summary>
    public PocPrivacyNoticeConfig PrivacyNotice { get; set; } = new();
}
