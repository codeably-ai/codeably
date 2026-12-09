namespace AgentSmith.Application.Services.Pocs;

/// <summary>2026-11-23-933db: the intake's verdict on an archive after inflating every file: the refusal and the check
/// that made it, or the manifest and the Dockerfile's facts.</summary>
public sealed record PocArchiveIntake(string? Refusal, string? Check, PocManifest? Manifest, PocDockerfile? Dockerfile)
{
    public bool IsRefused => Refusal is not null;

    /// <summary>2026-12-09-06d8: what was inflated, top folder stripped, for an admitted archive; empty for a refused one.</summary>
    internal IReadOnlyList<PocInflatedFile> Files { get; init; } = [];

    internal static PocArchiveIntake Refused(PocRuleRefusal refusal) => new(refusal.Reason, refusal.Check, null, null);
}
