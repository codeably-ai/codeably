namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>2026-12-20-7534a: the PoC sign-in's blocks of <c>pocs:</c>, beside the rest of <see cref="PocsConfig"/>.</summary>
public sealed partial class PocsConfig
{
    /// <summary>How long a PoC's sign-in holds.</summary>
    public PocSignInConfig SignIn { get; set; } = new();

    /// <summary>Who a PoC's viewers are — the claim their email is read from.</summary>
    public PocAudienceConfig Audience { get; set; } = new();
}
