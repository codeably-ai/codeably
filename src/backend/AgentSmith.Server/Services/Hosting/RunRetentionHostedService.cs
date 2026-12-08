using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services;
using AgentSmith.Contracts.Models.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Hosting;

/// <summary>
/// Runs the relational retention prune on a daily cadence (registered only when
/// persistence is configured). Bounds the RunEvent trail + non-final RunArtifact
/// growth; Run/RunRepo + the cost summary are kept. Idempotent, so safe on every
/// replica. 2026-12-07-dce3d: the same pass deletes front-desk thread exchanges idle
/// past dialogue.front_desk_retention_days, in a try of its own so a failed prune never skips it.
/// </summary>
public sealed class RunRetentionHostedService(
    IServiceProvider services,
    IConfigurationLoader loader,
    ServerContext server,
    TimeProvider clock,
    ILogger<RunRetentionHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Cadence = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PassAsync(stoppingToken);
                await Task.Delay(Cadence, stoppingToken);
            }
            catch (OperationCanceledException) { break; }
        }
    }

    internal async Task PassAsync(CancellationToken ct)
    {
        try
        {
            // Scope per prune — RunRetentionService uses the scoped unit of work.
            using var scope = services.CreateScope();
            var retention = scope.ServiceProvider.GetRequiredService<RunRetentionService>();
            var pruned = await retention.PruneAsync(RunRetentionService.DefaultRetention, ct);
            if (pruned > 0) logger.LogInformation("Retention pruned {Count} aged rows", pruned);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Retention prune failed"); }
        await RemoveIdleExchangesAsync(ct);
    }

    private async Task RemoveIdleExchangesAsync(CancellationToken ct)
    {
        try
        {
            var days = loader.LoadConfig(server.ConfigPath).Dialogue.FrontDeskRetentionDays;
            if (days <= 0) return;
            using var scope = services.CreateScope();
            var now = clock.GetUtcNow();
            var removed = await scope.ServiceProvider.GetRequiredService<FrontDeskThreadRepository>()
                .RemoveIdleAsync(now.AddDays(-days), now.UtcTicks, ct);
            if (removed > 0)
                logger.LogInformation("Dropped {Count} front-desk thread exchange(s) idle more than {Days} day(s) "
                    + "(dialogue.front_desk_retention_days): an exchange is kept only while the conversation at the desk might go on.",
                    removed, days);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Front-desk exchange retention failed — retrying next pass");
        }
    }
}
