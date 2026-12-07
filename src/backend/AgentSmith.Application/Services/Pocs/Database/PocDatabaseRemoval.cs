using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Database;

/// <summary>2026-12-07-77d3b: PocRemove's part — a PoC that kept data in its target's database loses its schema and login
/// and its preview's. A PoC without a database needs nothing; a refusal keeps the row, so a retry drops them; a
/// target the settings no longer hold leaves them, said, because nothing could reach them.</summary>
public sealed class PocDatabaseRemoval(IPocVariableStore pocs, PocsConfigSource config, PocDatabaseProvisioning provisioning)
{
    /// <summary>What was dropped, or why not.</summary>
    public async Task<(string? Dropped, string? Refusal)> DropAsync(long pocId, CancellationToken ct)
    {
        if (await pocs.ReadAsync(pocId, ct) is not { } poc || !PocDatabaseKinds.AsksForDatabase(poc.DatabaseKind))
            return (null, null);
        if (Target(poc.Target) is not { } target)
            return ($"Its schemas stay: pocs.targets no longer holds '{poc.Target}'.", null);
        foreach (var names in new[] { PocDatabaseNames.For(poc.Name), PocDatabaseNames.PreviewFor(poc.Name) })
            if (await provisioning.DropAsync(target, names, ct) is { } refused) return (null, refused);
        return ($"Its schemas {PocDatabaseNames.For(poc.Name).Schema} and {PocDatabaseNames.PreviewFor(poc.Name).Schema} and their logins are dropped.", null);
    }

    private PocTargetConfig? Target(string name) =>
        config.Current().Targets.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
}
