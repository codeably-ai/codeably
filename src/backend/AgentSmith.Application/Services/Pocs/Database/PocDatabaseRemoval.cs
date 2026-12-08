using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Database;

/// <summary>2026-12-07-77d3b: PocRemove's part — the PoC's schema and login and its preview's are dropped whenever its target
/// names a database, whatever the PoC's DatabaseKind is now (after the code review of PR #1132: a PoC reshaped to 'no
/// database' kept the schemas it had made); the drops are drop-if-exists. A PoC that keeps data now fails on a refusal,
/// which keeps the row, so a retry drops them; for any other PoC a refusal is said and the removal goes on, so a PoC
/// without data never depends on the database being reachable. A target the settings no longer hold leaves them, said,
/// because nothing could reach them.</summary>
public sealed class PocDatabaseRemoval(IPocVariableStore pocs, PocsConfigSource config, PocDatabaseProvisioning provisioning)
{
    /// <summary>What was dropped, or why not.</summary>
    public async Task<(string? Dropped, string? Refusal)> DropAsync(long pocId, CancellationToken ct)
    {
        if (await pocs.ReadAsync(pocId, ct) is not { } poc) return (null, null);
        var keepsData = PocDatabaseKinds.AsksForDatabase(poc.DatabaseKind);
        if (Target(poc.Target) is not { } target)
            return (keepsData ? $"Its schemas stay: pocs.targets no longer holds '{poc.Target}'." : null, null);
        if (target.Database is null) return (null, null);
        var (own, preview) = (PocDatabaseNames.For(pocId), PocDatabaseNames.PreviewFor(pocId));
        foreach (var names in new[] { own, preview })
            if (await provisioning.DropAsync(target, names, ct) is { } refused)
                return keepsData ? (null, refused) : ($"Its schemas were not dropped, if it had any: {refused}.", null);
        return ($"Its schemas {own.Schema} and {preview.Schema} and their logins are dropped, where they existed.", null);
    }

    private PocTargetConfig? Target(string name) =>
        config.Current().Targets.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
}
