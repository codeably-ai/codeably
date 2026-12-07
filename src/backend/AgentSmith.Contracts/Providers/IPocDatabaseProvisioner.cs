using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Contracts.Providers;

/// <summary>
/// 2026-12-07-77d3b: creates and drops PoC schemas and their logins in one provider's database, with the admin connection
/// string of the target's pocs.targets[].database. Every call is idempotent; a failure throws the driver's exception.
/// </summary>
public interface IPocDatabaseProvisioner
{
    /// <summary>One of PocDatabaseProviders.</summary>
    string Provider { get; }

    /// <summary>The server's version line, read over the admin connection.</summary>
    Task<string> VersionAsync(string adminConnection, CancellationToken ct);

    /// <summary>The schema and a login owning only it, with this password (set again when the login exists).</summary>
    Task EnsureAsync(string adminConnection, PocDatabaseNames names, string password, CancellationToken ct);

    /// <summary>The schema with everything in it, and its login; nothing when neither exists.</summary>
    Task DropAsync(string adminConnection, PocDatabaseNames names, CancellationToken ct);

    /// <summary>The app's DB_URL for the login: the admin connection's host, port and database.</summary>
    string Url(string adminConnection, PocDatabaseNames names, string password);
}
