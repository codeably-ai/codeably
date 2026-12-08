using AgentSmith.Application.Services.Health;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Hosting;
using Microsoft.Extensions.Hosting;

namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the 'poc-preview' subsystem — under its own leader lease, rebuilt by <see cref="LeaderEpochLoop"/> on
/// every config epoch like poc-lifetime, it runs a <see cref="PocPreviewSleeper"/> pass every <see cref="PassSeconds"/>. It is
/// idle while pocs.enabled is off or no target exists.
/// </summary>
public sealed class PocPreviewHostedService(
    IServiceProvider services, ServerContext serverContext, IConfigurationLoader configLoader, ILogger<PocPreviewHostedService> logger)
    : BackgroundService
{
    public const string Subsystem = "poc-preview";
    private const string LeaseKey = "agentsmith:leader:poc-preview";

    /// <summary>How often idle previews are looked at: a preview sleeps at most this much after pocs.preview.idle_seconds.</summary>
    public const int PassSeconds = 30; // not a limit: the sleeper's cadence, bounding no input
    private readonly SubsystemHealth _health = new(Subsystem);

    public ISubsystemHealth Health => _health;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var retry = configLoader.LoadConfig(serverContext.ConfigPath).Queue.RedisRetryIntervalSeconds;
        return LeaderSubsystemRunner.RunAsync(services, _health, LeaseKey, ct =>
            services.GetRequiredService<LeaderEpochLoop>().RunAsync(Subsystem, PassesAsync, ct), retry, stoppingToken);
    }

    public async Task PassesAsync(AgentSmithConfig config, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(config);
        while (!ct.IsCancellationRequested)
        {
            try { await PassAsync(config, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogWarning(ex, "PoC preview pass failed; retried next interval"); }
            await Task.Delay(TimeSpan.FromSeconds(PassSeconds), ct);
        }
    }

    internal async Task PassAsync(AgentSmithConfig config, CancellationToken ct)
    {
        if (!services.GetRequiredService<PocsGate>().Enabled(config) || config.Pocs.Targets.Count == 0) return;
        await using var scope = services.CreateAsyncScope();
        var started = await scope.ServiceProvider.GetRequiredService<PocPreviewSleeper>().RunAsync(config.Pocs.Preview, ct);
        if (started > 0) logger.LogInformation("PoC preview pass put {Count} preview(s) to sleep", started);
    }
}
