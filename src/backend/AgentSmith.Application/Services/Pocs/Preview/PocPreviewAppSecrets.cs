using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-14-666cd: the PoC's own secrets (SecretScope.Poc) added to the preview's seal, as the deployment seals them —
/// the preview's own values win, and a reserved name (the preview's or the database's) stays theirs. Answers the merged
/// values and the PoC secret names the app container reads, or the first PoC secret that cannot be read, named, as the
/// deployment's seal refuses it.
/// </summary>
public sealed class PocPreviewAppSecrets(IPocVariableValues values)
{
    public async Task<(IReadOnlyDictionary<string, SecretInput>? Values, IReadOnlyList<string> AppSecrets, string? Refusal)> MergeAsync(
        long pocId, IReadOnlyDictionary<string, SecretInput> own, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(own);
        var stored = await values.ReadAsync(pocId, ct);
        if (stored.Unreadable.Keys.Where(name => !IsReserved(name)).Order(StringComparer.Ordinal).FirstOrDefault() is { } unreadable)
            return (null, [], $"the PoC's secret {unreadable} cannot be read: {stored.Unreadable[unreadable]}");
        var merged = new Dictionary<string, SecretInput>(own, StringComparer.Ordinal);
        var app = stored.Values.Keys.Where(name => !merged.ContainsKey(name) && !IsReserved(name)).Order(StringComparer.Ordinal).ToList();
        foreach (var name in app) merged[name] = stored.Values[name];
        return (merged, app, null);
    }

    internal static bool IsReserved(string name) =>
        PocPreviewSecretNames.Reserved.Contains(name) || PocDatabaseVariables.Reserved.Contains(name);
}
