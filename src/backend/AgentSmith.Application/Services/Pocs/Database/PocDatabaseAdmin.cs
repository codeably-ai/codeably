using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;

namespace AgentSmith.Application.Services.Pocs.Database;

/// <summary>2026-12-07-77d3b: a target's database as the server reaches it — the provisioner of its provider and the admin
/// connection string from the secrets catalog — or the reason it cannot, naming the key and never a value.</summary>
public sealed class PocDatabaseAdmin(IEnumerable<IPocDatabaseProvisioner> provisioners, ISecretValues secrets)
{
    public (IPocDatabaseProvisioner? Provisioner, string? Connection, string? Refusal) Resolve(PocTargetConfig target)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (target.Database is not { } database)
            return (null, null, $"{PocDatabaseConfig.Key} of target '{target.Name}' is not set, so no PoC on it can keep data in a database");
        if (database.Problems(target.Name).FirstOrDefault() is { } problem) return (null, null, problem);
        if (provisioners.FirstOrDefault(p => p.Provider == database.Provider) is not { } provisioner)
            return (null, null, $"this composition has no {database.Provider} provisioner for {PocDatabaseConfig.Key}.provider of target '{target.Name}'");
        if (secrets.Resolve(database.AdminSecret) is not { } connection)
            return (null, null, secrets.Unreadable(database.AdminSecret) is { } reason
                ? $"the stored value of secret '{database.AdminSecret}' cannot be read: {reason}"
                : $"{PocDatabaseConfig.Key}.admin_secret of target '{target.Name}' names '{database.AdminSecret}', which has no value in the secrets catalog");
        return (provisioner, connection, null);
    }
}
