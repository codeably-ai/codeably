using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// 2026-12-07-77d3b: the one shared database of a PoC target, from <c>pocs.targets[].database</c>. A PoC that asks for
/// data gets its own schema and login there; the codeably server creates and drops them itself, so it must reach the
/// database. <see cref="AdminSecret"/> names the catalog secret holding the connection string of a login that may
/// create schemas and logins; it never leaves codeably.
/// </summary>
public sealed class PocDatabaseConfig
{
    public const string Key = "pocs.targets[].database";

    /// <summary>One of <see cref="PocDatabaseProviders"/>.</summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>The catalog secret holding the admin connection string.</summary>
    public string AdminSecret { get; set; } = string.Empty;

    /// <summary>What is wrong with these values, one sentence each naming the key, the value and the reason. Whether
    /// <see cref="AdminSecret"/> names a catalog secret is a load finding (PocTargetReferences).</summary>
    public IEnumerable<string> Problems(string target)
    {
        if (!PocDatabaseProviders.All.Contains(Provider))
            yield return $"{Key}.provider of target '{target}' is '{Provider}'; it must be {string.Join(" or ", PocDatabaseProviders.All)}, "
                + "the databases codeably creates PoC schemas in";
        if (string.IsNullOrWhiteSpace(AdminSecret))
            yield return $"{Key}.admin_secret of target '{target}' is empty; name the catalog secret holding the admin connection "
                + "string, because codeably creates each PoC's schema and login with it";
    }
}
