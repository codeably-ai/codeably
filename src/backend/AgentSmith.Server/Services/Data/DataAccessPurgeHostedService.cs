using AgentSmith.Application.Services.Health;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Server.Services.Hosting;
using Microsoft.Extensions.Hosting;

namespace AgentSmith.Server.Services.Data;

/// <summary>
/// 2026-12-20-7534f: the 'data-access-purge' subsystem — under its own leader lease, rebuilt by <see cref="LeaderEpochLoop"/>
/// on every config epoch like branch-cleanup, it runs a <see cref="DataAccessPurgePass"/> at once and then daily. Not gated on
/// pocs.enabled: runs read connections without any PoC. It starts runs and writes nothing itself.
/// </summary>
public sealed class DataAccessPurgeHostedService(
    IServiceProvider services, ServerContext serverContext, IConfigurationLoader configLoader, ILogger<DataAccessPurgeHostedService> logger)
    : BackgroundService
{
    public const string Subsystem = "data-access-purge";
    private const string LeaseKey = "agentsmith:leader:data-access-purge";
    private readonly SubsystemHealth _health = new(Subsystem);

    public ISubsystemHealth Health => _health;

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var retry = configLoader.LoadConfig(serverContext.ConfigPath).Queue.RedisRetryIntervalSeconds;
        return LeaderSubsystemRunner.RunAsync(services, _health, LeaseKey, ct =>
            services.GetRequiredService<LeaderEpochLoop>().RunAsync(Subsystem, PassesAsync, ct), retry, stoppingToken);
    }

    /// <summary>The passes of one config epoch: the first at once, the rest a day apart.</summary>
    public async Task PassesAsync(AgentSmithConfig config, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await PassAsync(ct);
            await Task.Delay(DataAccessPurgePass.PurgeEvery, ct);
        }
    }

    /// <summary>One pass; whether it started a purge run. A failed pass is logged and retried the next day.</summary>
    internal async Task<bool> PassAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<DataAccessPurgePass>().RunAsync(ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Access log purge pass failed; retried next day");
            return false;
        }
    }
}
