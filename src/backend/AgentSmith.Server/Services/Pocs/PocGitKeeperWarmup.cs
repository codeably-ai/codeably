using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Keeper;
using Microsoft.Extensions.Hosting;

namespace AgentSmith.Server.Services.Pocs;

/// <summary>
/// 2026-12-17-3524a: with pocs.git_sandbox.warm_on_start (and PoCs on, keep_seconds above 0), takes one lease on the kept
/// PoC git sandbox once the server has started (its launcher waits for ApplicationStarted) and ends it at once, so the
/// sandbox is held before the first PoC git operation. A failure is logged and changes nothing else; startup never waits.
/// </summary>
public sealed class PocGitKeeperWarmup(PocsConfigSource config, PocGitKeeper keeper, ILogger<PocGitKeeperWarmup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var pocs = config.Current();
            if (!pocs.Enabled || !pocs.GitSandbox.WarmOnStart || pocs.GitSandbox.KeepSeconds <= 0) return;
            await using (await keeper.LeaseAsync(TimeSpan.FromSeconds(pocs.GitSandbox.KeepSeconds), stoppingToken)) { }
            logger.LogInformation("The kept PoC git sandbox is warm");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogDebug("The PoC git sandbox warm-up stopped with the server");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not warm the kept PoC git sandbox; the first PoC git operation starts it");
        }
    }
}
