using System.Security.Cryptography;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Application.Services.Pocs.Database;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the preview's own secret values, kept in its scope (SecretScope.PocPreview) apart from the PoC's —
/// POC_SYNC_TOKEN and POC_VIEW_KEY minted once and reused, and for a PoC that keeps data in a database the preview schema's
/// DB_URL and DB_SCHEMA (77d3b's provisioner, login poc_&lt;id&gt;_preview, its stored password reused). Answers the values
/// to seal, or the first refusal. 2026-12-20-7534j: a ticket branch preview keeps its token and key in its own scope
/// (SecretScope.Preview) and has no database.
/// </summary>
public sealed class PocPreviewSecrets(IPocVariableValues values, SecretWrite secrets, PocDatabaseProvisioning provisioning)
{
    public const string Actor = "poc-preview";
    private const int TokenBytes = 32; // not a limit: the strength of a minted token, bounding no input

    public async Task<(IReadOnlyDictionary<string, SecretInput>? Values, string? Refusal)> EnsureAsync(
        PocPreviewSubject poc, PocTargetConfig target, string runId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var stored = await ReadAsync(poc, ct);
        if (stored.Unreadable.Keys.Order(StringComparer.Ordinal).FirstOrDefault() is { } unreadable)
            return (null, $"the preview's {unreadable} cannot be read: {stored.Unreadable[unreadable]}");
        var wanted = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var name in new[] { PocPreviewSecretNames.SyncToken, PocPreviewSecretNames.ViewKey })
            if (!stored.Values.ContainsKey(name)) wanted[name] = RandomNumberGenerator.GetHexString(TokenBytes * 2, lowercase: true);
        if (poc.PocId is { } pocId && PocDatabaseKinds.AsksForDatabase(poc.DatabaseKind))
        {
            var url = stored.Values.TryGetValue(PocDatabaseVariables.Url, out var held) ? held.Reveal() : null;
            var (connection, refused) = await provisioning.EnsureAsync(target, PocDatabaseNames.PreviewFor(pocId), url, ct);
            if (connection is null) return (null, $"the preview has no database: {refused}");
            (wanted[PocDatabaseVariables.Url], wanted[PocDatabaseVariables.Schema]) = (connection.Url, connection.Schema);
        }
        return await WriteAsync(poc.SecretScope, stored.Values, wanted, runId, ct);
    }

    /// <summary>The preview's own stored values, from its scope.</summary>
    public Task<PocVariableValues> ReadAsync(PocPreviewSubject preview, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(preview);
        return preview.PocId is { } pocId ? values.ReadPreviewAsync(pocId, ct) : values.ReadPreviewAsync(preview.Id, ct);
    }

    private async Task<(IReadOnlyDictionary<string, SecretInput>?, string?)> WriteAsync(
        SecretScope scope, IReadOnlyDictionary<string, SecretInput> held, Dictionary<string, string> wanted, string runId, CancellationToken ct)
    {
        var all = new Dictionary<string, SecretInput>(held, StringComparer.Ordinal);
        foreach (var (name, value) in wanted.Where(w => !held.TryGetValue(w.Key, out var h) || h.Reveal() != w.Value))
        {
            var report = await secrets.RunAsync(new SecretWriteRequest(name, SecretWriteRequest.Set, new SecretInput(value), Actor, scope), runId, ct);
            if (!report.Written) return (null, report.Line);
            all[name] = new SecretInput(value);
        }
        return (all, null);
    }
}
