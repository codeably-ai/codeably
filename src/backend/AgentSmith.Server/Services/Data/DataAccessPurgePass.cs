using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Acts;
using AgentSmith.Server.Services.Lifecycle;

namespace AgentSmith.Server.Services.Data;

/// <summary>
/// 2026-12-20-7534f: one pass of the access log's purge — when the latest data-access-purge run on '@agent-smith' did not
/// finish within the last day and none is live, it runs one through IActRun. It writes nothing itself: the run does.
/// </summary>
internal sealed class DataAccessPurgePass(
    PocLifetimeRunRepository runs, PocRunGateRepository gate, IActRun actRuns, TimeProvider clock, ILogger<DataAccessPurgePass> logger)
{
    public static readonly TimeSpan PurgeEvery = TimeSpan.FromDays(1); // not a limit: the spec's daily cadence of the purge

    /// <summary>Whether this pass started a purge run.</summary>
    public async Task<bool> RunAsync(CancellationToken ct)
    {
        var latest = await runs.LatestAsync(InstallationScope.Name, PipelinePresets.DataAccessPurgeName, ct);
        if (latest is { FinishedAt: { } finished } && clock.GetUtcNow() - finished < PurgeEvery) return false;
        if (latest is { FinishedAt: null } && await gate.IsLiveAsync(latest.Id, RunLivenessReaper.StaleAfter, ct)) return false;
        var result = await actRuns.RunAsync(InstallationScope.Name, PipelinePresets.DataAccessPurgeName, new Dictionary<string, object>());
        logger.LogInformation("Access log purge: {Outcome}", result.Message);
        return true;
    }
}
