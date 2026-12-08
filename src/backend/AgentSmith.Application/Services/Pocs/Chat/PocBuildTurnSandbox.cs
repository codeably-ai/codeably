using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: the one entry a PoC conversation's turn seeds as its sandboxes — the build sandbox its PocBuildCheckout
/// step opens, reached through the turn, so the master's surface has its address before the sandbox exists. A step sent
/// while there is none answers why. Disposing it disposes nothing: the turn keeps the sandbox.
/// </summary>
public sealed class PocBuildTurnSandbox(PocBuildTurn turn) : ISandbox, ISandboxWorkDirectory
{
    public const string Name = "poc";

    /// <summary>The PoC's folder: a relative path names a file of the PoC.</summary>
    public string WorkDirectory => PocBuildPaths.Root;

    public string JobId => turn.Sandbox?.Sandbox.JobId ?? Name;

    public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(step);
        return turn.Sandbox is { } sandbox
            ? sandbox.Sandbox.RunStepAsync(step, progress, cancellationToken)
            : Task.FromResult(new StepResult(StepResult.CurrentSchemaVersion, step.StepId, 1, false, 0,
                turn.Refusal ?? "This turn has no build sandbox."));
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
