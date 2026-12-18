using System.Globalization;
using AgentSmith.Application.Services.Builders;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Keeper;

/// <summary>
/// 2026-12-17-3524a: the kept PoC git sandbox's pod — spawned from the installation's defaults (no project, run or
/// conversation; no secrets, no package caches), labelled as a keeper, its agent told to wait out the keep before it exits
/// idle; marked in the shared store, renewed every <see cref="IPocGitKeeperMarks.RefreshEvery"/> until it goes; and
/// removed without the shutdown grace.
/// </summary>
public sealed class PocGitKeeperPods(
    ISandboxFactory factory, SandboxSpecBuilder specs, IPocGitKeeperMarks marks, TimeProvider clock, ILogger<PocGitKeeperPods> logger)
    : IDisposable
{
    public const string ProjectName = "poc-git";
    public const string IdleCyclesVariable = "CODEABLY_SANDBOX_MAX_IDLE_CYCLES";
    private const int IdleCycleSeconds = 60; // not a limit: the sandbox agent's idle poll (JobLoop.IdlePollTimeout)
    private readonly CancellationTokenSource _stopping = new();
    private CancellationTokenSource? _marking;

    public async Task<ISandbox> CreateAsync(TimeSpan keep, CancellationToken ct)
    {
        var spec = specs.Build(new ResolvedProject { Name = ProjectName }, language: null, pipelineName: null, noToolchain: true) with
        {
            Secrets = ResolvedSandboxSecrets.Empty, NoPackageCaches = true, PocGitKeeper = true,
            Env = new Dictionary<string, string>(StringComparer.Ordinal) { [IdleCyclesVariable] = IdleCycles(keep) },
        };
        var pod = await factory.CreateAsync(spec, ct);
        logger.LogInformation("Started the kept PoC git sandbox {JobId}, kept {Keep}s after its last use", pod.JobId, (int)keep.TotalSeconds);
        if (pod is IHoldableSandbox) StartMarking(pod.JobId);
        return pod;
    }

    public async Task RemoveAsync(IHoldableSandbox pod, string why)
    {
        ArgumentNullException.ThrowIfNull(pod);
        await ForgetAsync(pod.JobId);
        logger.LogInformation("Removing the kept PoC git sandbox {JobId}: {Why}", pod.JobId, why);
        try { await pod.ForceRemoveAsync(CancellationToken.None); }
        catch (Exception ex) { logger.LogWarning(ex, "Could not remove the kept PoC git sandbox {JobId}; the reapers collect it", pod.JobId); }
    }

    /// <summary>Stops renewing the mark of a pod that is gone, and clears it.</summary>
    public async Task ForgetAsync(string jobId)
    {
        _marking?.Cancel();
        _marking = null;
        try { await marks.ClearAsync(jobId, CancellationToken.None); }
        catch (Exception ex) { logger.LogWarning(ex, "Could not clear the mark of the kept PoC git sandbox {JobId}; it lapses", jobId); }
    }

    public void Dispose()
    {
        _stopping.Cancel();
        _stopping.Dispose();
    }

    private static string IdleCycles(TimeSpan keep) =>
        ((int)Math.Ceiling(keep.TotalSeconds / IdleCycleSeconds) + 1).ToString(CultureInfo.InvariantCulture);

    private void StartMarking(string jobId)
    {
        _marking?.Cancel();
        _marking = CancellationTokenSource.CreateLinkedTokenSource(_stopping.Token);
        _ = MarkAsync(jobId, _marking.Token);
    }

    private async Task MarkAsync(string jobId, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(IPocGitKeeperMarks.RefreshEvery, clock);
        try
        {
            do
            {
                try { await marks.MarkAsync(jobId, ct); }
                catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogWarning(ex, "Could not mark the kept PoC git sandbox {JobId}", jobId); }
            }
            while (await timer.WaitForNextTickAsync(ct));
        }
        catch (OperationCanceledException) { logger.LogDebug("Stopped marking the kept PoC git sandbox {JobId}", jobId); }
    }
}
