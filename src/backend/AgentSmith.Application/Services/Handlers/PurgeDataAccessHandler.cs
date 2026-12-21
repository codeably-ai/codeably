using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Data;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>2026-12-20-7534f: the one step of the daily data-access-purge run on the installation — deletes the access log
/// entries older than data_layer.access_log_retention_days and says how many.</summary>
public sealed class PurgeDataAccessHandler(
    IDataAccessLog log, DataLayerConfigSource config, TimeProvider clock, ILogger<PurgeDataAccessHandler> logger)
    : ICommandHandler<PurgeDataAccessContext>
{
    public async Task<CommandResult> ExecuteAsync(PurgeDataAccessContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var days = config.Current().AccessLogRetentionDays;
        var entries = await log.PurgeAsync(clock.GetUtcNow().AddDays(-days), cancellationToken);
        logger.LogInformation("Access log purge: {Entries} entries", entries);
        return CommandResult.Ok($"{entries} access log entr{(entries == 1 ? "y" : "ies")} older than {days} days (data_layer.access_log_retention_days) deleted.");
    }
}
