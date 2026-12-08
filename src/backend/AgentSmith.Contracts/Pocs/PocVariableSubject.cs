namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933dg: what the variable write and the sealing step read of a PoC — its project, name and
/// target, the fingerprint of what the GitOps branch holds sealed, and the plain variables. 2026-12-07-77d3b: and whether
/// it keeps data in the target's database (PocDatabaseKinds).</summary>
public sealed record PocVariableSubject(
    long PocId, string Name, string Project, string Target, string? SealFingerprint, string? PlainVariablesJson,
    string? DatabaseKind = null)
{
    public IReadOnlyList<PocPlainVariable> Plain => PocPlainVariables.Parse(PlainVariablesJson);
}
