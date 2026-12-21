using System.Globalization;
using AgentSmith.Application.Services;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Lifecycle;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.Deployment;

/// <summary>2026-12-20-7534i: starts a deploy-watch run and names the agent it runs as.</summary>
public interface IDeployWatchLauncher
{
    (string? AgentId, string? AgentProvider) AgentOf(ResolvedProject project);

    Task LaunchAsync(ResolvedProject project, DeployWatchLaunch launch, CancellationToken ct);
}

/// <summary>2026-12-20-7534i: what one watch compares — the record, its run id, the previous green version, T0 and the window.
/// </summary>
public sealed record DeployWatchLaunch(DeployRecord Record, string RunId, string? PreviousVersion, DateTimeOffset At, int WindowMinutes);

/// <summary>2026-12-20-7534i: the deploy launcher's shape (a queued row, then the queue) for the deploy-watch preset, with
/// string seeds so the request survives the queue; the clone is the context's repository when the record names one.</summary>
public sealed class DeployWatchLauncher(
    InitRunRepository runs, QueuedRunDispatch dispatch, IPipelineConfigResolver pipelines, ILogger<DeployWatchLauncher> logger)
    : IDeployWatchLauncher
{
    public (string? AgentId, string? AgentProvider) AgentOf(ResolvedProject project)
    {
        var pipeline = pipelines.Resolve(project, PipelinePresets.DeployWatchName);
        return (pipeline.AgentName, string.IsNullOrWhiteSpace(pipeline.Agent.Type) ? null : pipeline.Agent.Type);
    }

    public async Task LaunchAsync(ResolvedProject project, DeployWatchLaunch launch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(launch);
        var record = launch.Record;
        var repo = project.Repos.FirstOrDefault(r => string.Equals(r.Name, record.ContextRepo, StringComparison.OrdinalIgnoreCase));
        await runs.CreateQueuedRunAsync(launch.RunId, project.Name, PipelinePresets.DeployWatchName,
            repo is null ? [.. project.Repos.Select(r => r.Name)] : [repo.Name], $"starting — watching {record.Context} {record.Version} in {record.Environment}", ct);
        await dispatch.DispatchAsync(new PipelineRequest(project.Name, PipelinePresets.DeployWatchName, TicketId: null, Headless: true,
            RunId: launch.RunId, Context: Seeds(launch, repo?.Name)), ct);
        logger.LogInformation("Deploy watch of {Deploy} ({Version} in {Environment}) started as run {RunId}",
            record.RunId, record.Version, record.Environment, launch.RunId);
    }

    public static Dictionary<string, object> Seeds(DeployWatchLaunch launch, string? repo)
    {
        ArgumentNullException.ThrowIfNull(launch);
        var seeds = new Dictionary<string, object>
        {
            [ContextKeys.DeployWatchRecord] = launch.Record.RunId, [ContextKeys.DeployWatchEnvironment] = launch.Record.Environment,
            [ContextKeys.DeployWatchVersion] = launch.Record.Version,
            [ContextKeys.DeployWatchAt] = launch.At.ToString("O", CultureInfo.InvariantCulture),
            [ContextKeys.DeployWatchWindowMinutes] = launch.WindowMinutes.ToString(CultureInfo.InvariantCulture),
        };
        if (launch.PreviousVersion is { } previous) seeds[ContextKeys.DeployWatchPreviousVersion] = previous;
        if (repo is not null) seeds[ContextKeys.SourceOverrideRepo] = repo;
        return seeds;
    }
}
