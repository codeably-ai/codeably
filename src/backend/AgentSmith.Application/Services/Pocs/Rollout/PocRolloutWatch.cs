using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Rollout;

/// <summary>
/// 2026-11-23-c81ec: refreshes the PoC's Application once, then reads it and its live Deployments every
/// pocs.rollout.poll_seconds and judges each reading, one progress line per poll, until it settles, fails or the budget
/// ends. An unreachable Argo CD or a 5xx is a waiting reading; any other refusal ends the follow. Idempotent as a read: a
/// retried follow settles on its first poll when the cluster already holds the state. 2026-12-10-0bcea: the app-of-apps
/// is refreshed first (<see cref="PocRolloutExpected.Parent"/>), so it applies the new file at once instead of at Argo CD's
/// next poll; a parent it cannot find or refresh is a warning, and the follow reads on. 2026-12-17-3524b: it reads again
/// at an Argo CD event of the Application when one comes before the poll (<see cref="PocRolloutWake"/>).
/// </summary>
public sealed class PocRolloutWatch(PocRolloutVerdict verdict, PocRolloutLines lines, TimeProvider clock, ILogger<PocRolloutWatch> logger)
{
    public async Task<(PocRolloutReading Reading, bool Late)> WatchAsync(
        PipelineContext pipeline, IArgoCdClient argo, PocRolloutExpected expected, PocRolloutBudget budget, int pollSeconds,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(argo);
        ArgumentNullException.ThrowIfNull(expected);
        if (expected.Parent is { } hint) await RefreshParentAsync(argo, expected.Application, hint, ct);
        await RefreshAsync(argo, expected.Application, ct);
        await using var wake = new PocRolloutWake(argo, expected.Application, TimeSpan.FromSeconds(pollSeconds), clock, logger, ct);
        wake.Start();
        while (true)
        {
            await wake.DrainAsync();
            var reading = await ReadAsync(argo, expected, ct);
            await lines.ShowAsync(pipeline, reading.Line, ct);
            if (reading.Kind != PocRolloutReadingKind.Waiting) return (reading, false);
            if (clock.GetUtcNow() >= budget.Until) return (reading, true);
            await wake.WaitAsync();
        }
    }

    private async Task RefreshParentAsync(IArgoCdClient argo, string child, ArgoParentHint hint, CancellationToken ct)
    {
        try
        {
            if (await argo.FindParentAsync(child, hint, ct) is { } parent) await argo.RefreshAsync(parent, ct);
            else logger.LogWarning("No app-of-apps over {Repos} at '{Path}' is visible to the target's Argo CD token in its project; "
                + "{Application} waits for Argo CD's own poll", string.Join(", ", hint.RepoUrls), hint.Path, child);
        }
        catch (ArgoCdException ex)
        {
            logger.LogWarning(ex, "The app-of-apps of {Application} could not be refreshed; it waits for Argo CD's own poll", child);
        }
    }

    private async Task RefreshAsync(IArgoCdClient argo, string application, CancellationToken ct)
    {
        try
        {
            await argo.RefreshAsync(application, ct);
        }
        catch (ArgoCdException ex) when (ex.IsTransient)
        {
            logger.LogInformation(ex, "The refresh of {Application} was not answered; the follow reads on", application);
        }
    }

    private async Task<PocRolloutReading> ReadAsync(IArgoCdClient argo, PocRolloutExpected expected, CancellationToken ct)
    {
        try
        {
            var app = await argo.GetApplicationAsync(expected.Application, ct);
            var live = app is null || expected.Absent ? [] : await argo.GetLiveDeploymentsAsync(expected.Application, ct);
            return verdict.Judge(expected, app, live);
        }
        catch (ArgoCdException ex) when (ex.IsTransient)
        {
            logger.LogInformation(ex, "A rollout reading of {Application} was not answered", expected.Application);
            return new PocRolloutReading(PocRolloutReadingKind.Waiting, $"no reading: {ex.Message}");
        }
    }
}
