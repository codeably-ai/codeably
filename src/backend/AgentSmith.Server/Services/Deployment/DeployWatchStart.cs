using AgentSmith.Application.Services;
using AgentSmith.Application.Services.Connections;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Deployment;

/// <summary>
/// 2026-12-20-7534i: the deploy follow's watch start. A record that settled green gets one deploy-watch run once settle +
/// rollout lag + window have passed, if the project's window is above 0 and a connection of the record's environment would
/// answer the preset's agent. The decision is a compare-and-set on WatchRunId, so it is taken once: a run id, or empty for
/// no watch, with why on the record's note when it is not simply off.
/// </summary>
public sealed class DeployWatchStart(
    DeployWatchRepository records, ConnectionSelection selection, IDeployWatchLauncher launcher, TimeProvider clock,
    ILogger<DeployWatchStart> logger)
{
    public async Task StartDueAsync(AgentSmithConfig config, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(config);
        var now = clock.GetUtcNow();
        foreach (var record in await records.UndecidedAsync(config.Tickets.PrRereadOpenCap, ct))
        {
            var project = config.Projects.GetValueOrDefault(record.Project);
            var watch = project?.DeployWatch;
            if (project is null || watch is null || watch.WindowMinutes <= 0 || !DeployFollowVerdict.Succeeded(record))
            {
                await records.DecideAsync(record.RunId, string.Empty, record.Note, ct);
                continue;
            }
            var (agent, provider) = launcher.AgentOf(project);
            var choice = selection.Select(project.Name, agent, provider).InEnvironment(record.Environment);
            if (choice.Mounted.Count == 0)
            {
                await records.DecideAsync(record.RunId, string.Empty, Noted(record, $"no deploy watch: no connection of environment "
                    + $"'{record.Environment.Trim()}' answers agent '{agent ?? provider}'"), ct);
                continue;
            }
            var at = new DateTimeOffset(record.SettledAtTicks!.Value, TimeSpan.Zero).AddMinutes(watch.RolloutLagMinutes);
            if (now < at.AddMinutes(watch.WindowMinutes)) continue;
            await StartAsync(project, record, at, watch.WindowMinutes, ct);
        }
    }

    private async Task StartAsync(ResolvedProject project, DeployRecord record, DateTimeOffset at, int window, CancellationToken ct)
    {
        var runId = RunIdGenerator.Generate(clock.GetUtcNow());
        if (!await records.DecideAsync(record.RunId, runId, Noted(record, $"deploy watch started as run {runId}"), ct)) return;
        try
        {
            var previous = await records.PreviousGreenVersionAsync(record, ct);
            await launcher.LaunchAsync(project, new DeployWatchLaunch(record, runId, previous, at, window), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Deploy watch of {Deploy} did not start; the next pass tries again", record.RunId);
            await records.ReleaseAsync(record.RunId, runId, record.Note, CancellationToken.None);
        }
    }

    private static string Noted(DeployRecord record, string line) =>
        string.IsNullOrWhiteSpace(record.Note) ? line : $"{record.Note}; {line}";
}
