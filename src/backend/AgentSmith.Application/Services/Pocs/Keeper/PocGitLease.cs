using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Entities;
using AgentSmith.Sandbox.Wire;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Keeper;

/// <summary>
/// 2026-12-17-3524a: one PoC git operation's share of the kept sandbox — a folder of its own under /work/jobs, made when the
/// lease opens and removed when it ends, every step rooted in it as <see cref="Sandbox.RepoSandbox"/> roots a repository's.
/// The removal runs after every step the operation pushed: a step whose caller was cancelled may still run in the agent,
/// which takes steps one at a time, so the removal is given that step's time on top of its own and the lease is released
/// only once it answered. A removal that did not answer releases the lease as unhealthy, and the keeper removes the pod.
/// </summary>
public sealed class PocGitLease(ISandbox pod, Func<bool, ValueTask> release, ILogger logger)
    : ISandbox, ISandboxWrapper, ISandboxWorkDirectory
{
    public const string JobsFolder = "jobs";
    private const int FolderStepSeconds = 60; // not a limit: what mkdir and rm of one clone's folder take, with room
    private readonly string _name = Guid.NewGuid().ToString("N");
    private int _cancelledSeconds;
    private int _disposed;

    public string WorkDirectory => $"{Repository.WorkspaceRoot}/{JobsFolder}/{_name}";

    public ISandbox Inner => pod;

    public string JobId => pod.JobId;

    /// <summary>Makes the lease's folder; a failure ends the lease and throws.</summary>
    public async Task OpenAsync(CancellationToken ct)
    {
        try
        {
            var result = await pod.RunStepAsync(FolderStep("mkdir", "-p", FolderStepSeconds), null, ct);
            if (result.ExitCode != 0)
                throw new InvalidOperationException($"Making the work folder {WorkDirectory} failed (exit {result.ExitCode}): "
                    + (result.ErrorMessage ?? result.OutputContent ?? string.Empty).Trim());
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(step);
        try
        {
            return await pod.RunStepAsync(Rooted(step), progress, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Interlocked.Exchange(ref _cancelledSeconds, Math.Max(Volatile.Read(ref _cancelledSeconds), step.TimeoutSeconds));
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1) return;
        await release(await RemoveFolderAsync());
    }

    private async Task<bool> RemoveFolderAsync()
    {
        try
        {
            var step = FolderStep("rm", "-rf", FolderStepSeconds + Volatile.Read(ref _cancelledSeconds));
            var result = await pod.RunStepAsync(step, null, CancellationToken.None);
            if (result.ExitCode == 0) return true;
            logger.LogWarning("Removing the PoC git work folder {Folder} failed (exit {Exit}); the kept sandbox goes", WorkDirectory, result.ExitCode);
            return false;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Removing the PoC git work folder {Folder} failed; the kept sandbox goes", WorkDirectory);
            return false;
        }
    }

    // The folder argument is relative to the workspace root: a backend translates a working directory, never an argument.
    private Step FolderStep(string command, string flag, int seconds) =>
        new(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: command, Args: [flag, $"{JobsFolder}/{_name}"],
            WorkingDirectory: Repository.WorkspaceRoot, TimeoutSeconds: seconds);

    private Step Rooted(Step step)
    {
        var directory = Under(WorkDirectory, step.WorkingDirectory) ?? WorkDirectory;
        return step with { WorkingDirectory = directory, Path = Under(directory, step.Path), RenameTo = Under(directory, step.RenameTo) };
    }

    private static string? Under(string root, string? path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (path.StartsWith('/')) return path;
        if (path is "." or "./") return root;
        return $"{root}/{(path.StartsWith("./", StringComparison.Ordinal) ? path[2..] : path)}";
    }
}
