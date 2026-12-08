using System.Data.Common;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Providers;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Services.Providers.DraftChecks;

/// <summary>
/// 2026-12-07-77d3b: the Test action of a PoC target's database section. The draft's own problems refuse it before any
/// connection; the admin secret is read from the secrets catalog; then the server connects with it and reports the
/// version — PoC runs provision from the server, so the server is the one that must reach the database. Nothing is created.
/// </summary>
public sealed class PocDatabaseDraftCheck(
    IEnumerable<IPocDatabaseProvisioner> provisioners, ISecretValues secrets, ILogger<PocDatabaseDraftCheck> logger)
    : IPocDatabaseDraftCheck
{
    public async Task<DraftCheckReport> RunAsync(PocDatabaseCheckRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var problems = request.Database.Problems(request.Target).ToList();
        if (problems.Count > 0) return new DraftCheckReport([DraftCheckStep.Fail(DraftCheckStep.Values, string.Join("; ", problems))]);
        var name = request.Database.AdminSecret;
        if (secrets.Resolve(name) is not { } connection)
            return new DraftCheckReport([DraftCheckStep.Fail(DraftCheckStep.Secret, secrets.Unreadable(name) is { } reason
                ? $"The stored value of secret '{name}' cannot be read: {reason}"
                : $"{PocDatabaseConfig.Key}.admin_secret names '{name}', which is not a secret of the secrets catalog with a value.")]);
        var secret = DraftCheckStep.Pass(DraftCheckStep.Secret, $"Secret '{name}' has a value.");
        var provisioner = provisioners.FirstOrDefault(p => p.Provider == request.Database.Provider);
        if (provisioner is null)
            return new DraftCheckReport([secret, DraftCheckStep.Fail(DraftCheckStep.Host, $"This server has no {request.Database.Provider} provisioner.")]);
        return new DraftCheckReport([secret, await HostAsync(provisioner, connection, cancellationToken)]);
    }

    private async Task<DraftCheckStep> HostAsync(IPocDatabaseProvisioner provisioner, string connection, CancellationToken ct)
    {
        try
        {
            var version = await provisioner.VersionAsync(connection, ct);
            return DraftCheckStep.Pass(DraftCheckStep.Host, $"The server reaches the database: {version}");
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException or ArgumentException)
        {
            logger.LogInformation(ex, "The PoC database draft check could not connect");
            return DraftCheckStep.Fail(DraftCheckStep.Host, $"The server cannot reach the database with that connection string: {ex.Message}");
        }
    }
}
