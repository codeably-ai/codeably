using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Database;

/// <summary>2026-12-07-77d3b: hands an ensured schema to the PoC's app the way every variable reaches it — DB_URL and
/// DB_SCHEMA as secrets in the PoC's scope (sealed by SealPocVariables), DB_PROVIDER as a plain variable on its row.
/// Answers the first refusal SecretWrite gave, or null.</summary>
public sealed class PocDatabaseVariableWriter(SecretWrite secrets, IPocVariableStore store, TimeProvider clock)
{
    public const string Actor = "poc-database";

    public async Task<string?> WriteAsync(PocVariableSubject poc, PocDatabaseConnection connection, string runId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(connection);
        var scope = SecretScope.Poc(poc.PocId);
        foreach (var (name, value) in new[] { (PocDatabaseVariables.Url, connection.Url), (PocDatabaseVariables.Schema, connection.Schema) })
        {
            var report = await secrets.RunAsync(new SecretWriteRequest(name, SecretWriteRequest.Set, new SecretInput(value), Actor, scope), runId, ct);
            if (!report.Written) return report.Line;
        }
        var plain = poc.Plain.Where(v => v.Name != PocDatabaseVariables.Provider).ToList();
        plain.Add(new PocPlainVariable(PocDatabaseVariables.Provider, connection.Provider, Actor, clock.GetUtcNow()));
        await store.WritePlainAsync(poc.PocId, PocPlainVariables.ToJson(plain), ct);
        return null;
    }
}
