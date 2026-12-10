namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933dc: the scan stages of a revision — the code scan here, the image scan from 933dd; those two can
/// block it and key OverruledIdsJson. 2026-12-10-0e50b: <see cref="Live"/>, the check of the live address after the rollout,
/// only ever notes and never blocks.</summary>
public static class PocScanStages
{
    public const string Code = "code";
    public const string Image = "image";
    public const string Live = "live";
}
