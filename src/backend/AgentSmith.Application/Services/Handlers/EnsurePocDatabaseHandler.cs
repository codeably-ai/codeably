using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Database;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3b: in poc-deploy before SealPocVariables — a PoC that keeps data in its target's database gets its
/// schema and login ensured there (<see cref="PocDatabaseProvisioning"/>, the password of the DB_URL stored before
/// reused), and DB_URL, DB_SCHEMA and DB_PROVIDER written as its variables for the seal. A PoC without one is a no-op.
/// </summary>
public sealed class EnsurePocDatabaseHandler(
    IPocVariableStore store, IPocVariableValues values, PocsConfigSource config, PocDatabaseProvisioning provisioning,
    PocDatabaseVariableWriter writer, ILogger<EnsurePocDatabaseHandler> logger) : ICommandHandler<EnsurePocDatabaseContext>
{
    public async Task<CommandResult> ExecuteAsync(EnsurePocDatabaseContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Seeds.PocId is not { } pocId || await store.ReadAsync(pocId, cancellationToken) is not { } poc)
            return CommandResult.Fail("A PoC run's database step needs the PoC it was seeded with; none was found.");
        if (!PocDatabaseKinds.AsksForDatabase(poc.DatabaseKind))
            return CommandResult.Ok($"'{poc.Name}' keeps no data in a database; nothing to ensure.");
        if (config.Current().Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return CommandResult.Fail($"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds.");
        var stored = await values.ReadAsync(pocId, cancellationToken);
        var storedUrl = stored.Values.TryGetValue(PocDatabaseVariables.Url, out var url) ? url.Reveal() : null;
        var (connection, refused) = await provisioning.EnsureAsync(target, PocDatabaseNames.For(poc.Name), storedUrl, cancellationToken);
        if (connection is null) return CommandResult.Fail($"'{poc.Name}' has no database: {refused}.");
        var runId = context.Pipeline.TryGet<string>(ContextKeys.RunId, out var id) ? id ?? string.Empty : string.Empty;
        if (await writer.WriteAsync(poc, connection, runId, cancellationToken) is { } notWritten)
            return CommandResult.Fail($"'{poc.Name}' has its schema {connection.Schema}, but its variables were not written: {notWritten}");
        logger.LogInformation("PoC {PocId} has its schema {Schema} ({Provider})", pocId, connection.Schema, connection.Provider);
        return CommandResult.Ok($"'{poc.Name}' keeps its data in the schema {connection.Schema} ({connection.Provider}); "
            + $"{PocDatabaseVariables.Url} and {PocDatabaseVariables.Schema} are sealed next, {PocDatabaseVariables.Provider} is plain.");
    }
}
