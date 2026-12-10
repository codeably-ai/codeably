namespace AgentSmith.Server.Services.Pocs.Revisions;

/// <summary>2026-12-02-765fe: a revision's code scan and image scan, told apart. 2026-12-10-0e50b: <see cref="Live"/>, the
/// check of the live address after the rollout — passed (with notes) once it ran, not-run before.</summary>
internal sealed record PocScanFacts(PocScanFact Code, PocScanFact Image)
{
    public PocScanFact? Live { get; init; }
}
