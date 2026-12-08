using System.Data.Common;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Database;

/// <summary>
/// 2026-12-07-77d3b: the one way a PoC schema comes to be and goes — the PoC's (EnsurePocDatabase, PocRemove) and the
/// preview's (77d3e calls it with <see cref="PocDatabaseNames.PreviewFor"/> and keeps the answer in the preview's own
/// secret scope). Ensure reuses the password of the DB_URL stored before, so a second run hands the app the same
/// connection; without one it mints a password. Run by the server: it must reach the database.
/// </summary>
public sealed class PocDatabaseProvisioning(
    PocDatabaseAdmin admin, PocDatabasePasswordMint mint, ILogger<PocDatabaseProvisioning> logger)
{
    public async Task<(PocDatabaseConnection? Connection, string? Refusal)> EnsureAsync(
        PocTargetConfig target, PocDatabaseNames names, string? storedUrl, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(names);
        var (provisioner, connection, refusal) = admin.Resolve(target);
        if (provisioner is null) return (null, refusal);
        var password = PasswordOf(storedUrl) ?? mint.Mint();
        var failed = await TryAsync(() => provisioner.EnsureAsync(connection!, names, password, ct), "create", names);
        if (failed is not null) return (null, failed);
        var url = provisioner.Url(connection!, names, password);
        return (new PocDatabaseConnection(url, names.Schema, PocDatabaseProviders.AppName(provisioner.Provider)), null);
    }

    /// <summary>Drops the schema and its login; null when they are gone, else why not.</summary>
    public async Task<string?> DropAsync(PocTargetConfig target, PocDatabaseNames names, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(names);
        var (provisioner, connection, refusal) = admin.Resolve(target);
        return provisioner is null ? refusal : await TryAsync(() => provisioner.DropAsync(connection!, names, ct), "drop", names);
    }

    // The password a stored DB_URL carries in its user info; null when there is none to reuse.
    private static string? PasswordOf(string? storedUrl)
    {
        if (!Uri.TryCreate(storedUrl, UriKind.Absolute, out var uri)) return null;
        var colon = uri.UserInfo.IndexOf(':');
        var password = colon < 0 ? string.Empty : Uri.UnescapeDataString(uri.UserInfo[(colon + 1)..]);
        return password.Length > 0 && password.All(char.IsAsciiLetterOrDigit) ? password : null;
    }

    private async Task<string?> TryAsync(Func<Task> act, string verb, PocDatabaseNames names)
    {
        try
        {
            await act();
            return null;
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException or ArgumentException)
        {
            logger.LogWarning(ex, "The PoC schema {Schema} could not be {Verb}ed", names.Schema, verb);
            return $"the schema {names.Schema} and its login could not be {(verb == "drop" ? "dropped" : "created")}: {ex.Message}";
        }
    }
}
