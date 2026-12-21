using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Domain.Models;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.DeployWatch;

/// <summary>
/// 2026-12-20-7534i: maps the specs a deploy shipped to the files they changed, in the run's full clone, and seeds the
/// master's question and closing with the windows and that map. A version that is no ref — or no earlier green deploy to
/// compare from — turns attribution off and says so; the watch still compares the signatures.
/// </summary>
public sealed class DeployWatchChangesHandler : ICommandHandler<DeployWatchChangesContext>
{
    public async Task<CommandResult> ExecuteAsync(DeployWatchChangesContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pipeline = context.Pipeline;
        var changes = await ChangesAsync(pipeline, cancellationToken);
        pipeline.Set(ContextKeys.InvestigationQuestion, DeployWatchPrompt.Question(pipeline, changes));
        pipeline.Set(ContextKeys.FindingClosing, DeployWatchPrompt.Closing);
        return CommandResult.Ok(changes.Off is { } off ? $"Attribution is off: {off}"
            : $"{changes.Specs.Count} spec(s) mapped to their files, {changes.Unattributed.Count} unattributed.");
    }

    public static async Task<DeployWatchChangeSet> ChangesAsync(PipelineContext pipeline, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        var version = pipeline.Text(ContextKeys.DeployWatchVersion);
        var previous = pipeline.Text(ContextKeys.DeployWatchPreviousVersion);
        if (version is null || previous is null)
            return DeployWatchChangeSet.AttributionOff("no earlier green deploy of this environment to compare from.");
        if (!pipeline.TryGet<ISandbox>(ContextKeys.Sandbox, out var sandbox) || sandbox is null)
            return DeployWatchChangeSet.AttributionOff("the run holds no clone of the context's repository.");
        foreach (var rev in new[] { previous, version })
            if (await GitAsync(pipeline, sandbox, ["rev-parse", "--verify", "--quiet", rev + "^{commit}"], ct) is null)
                return DeployWatchChangeSet.AttributionOff($"version '{rev}' is no git ref of the context's repository.");
        return await GitAsync(pipeline, sandbox, DeployWatchChanges.LogArgs(previous, version), ct) is { } log
            ? DeployWatchChanges.Parse(log)
            : DeployWatchChangeSet.AttributionOff($"git log {previous}..{version} did not answer.");
    }

    private static async Task<string?> GitAsync(PipelineContext pipeline, ISandbox sandbox, IReadOnlyList<string> args, CancellationToken ct)
    {
        var timeout = pipeline.TryGet<int>(ContextKeys.StepTimeoutSeconds, out var seconds) && seconds > 0 ? seconds : Step.DefaultTimeoutSeconds;
        var result = await sandbox.RunStepAsync(new Step(Step.CurrentSchemaVersion, Guid.NewGuid(), StepKind.Run, Command: "git",
            Args: args, TimeoutSeconds: timeout), null, ct); // the run's step cap (ContextKeys.StepTimeoutSeconds)
        return result is { ExitCode: 0, TimedOut: false } ? result.OutputContent ?? string.Empty : null;
    }
}
