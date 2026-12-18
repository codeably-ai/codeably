using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Tests.Pocs.Keeper;

/// <summary>2026-12-17-3524a: a holdable sandbox that records its steps and runs them one at a time, as the agent does; a
/// step whose command is in <see cref="Blocking"/> runs until <see cref="Finish"/> releases it, whatever its caller does.</summary>
internal sealed class FakeKeptPod(string jobId) : IHoldableSandbox
{
    private readonly SemaphoreSlim _agent = new(1, 1);
    private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public string JobId => jobId;

    public List<Step> Steps { get; } = [];

    public string? Blocking { get; set; }

    public bool ForceRemoved { get; private set; }

    public bool Disposed { get; private set; }

    public void Finish() => _finished.TrySetResult();

    public async Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken cancellationToken)
    {
        lock (Steps) Steps.Add(step);
        var ran = RunAsync(step);
        return await ran.WaitAsync(cancellationToken);
    }

    private async Task<StepResult> RunAsync(Step step)
    {
        await _agent.WaitAsync();
        try
        {
            if (step.Command == Blocking) await _finished.Task;
            return new StepResult(StepResult.CurrentSchemaVersion, step.StepId, ExitCode: 0, TimedOut: false, DurationSeconds: 0.01, ErrorMessage: null, OutputContent: "");
        }
        finally { _agent.Release(); }
    }

    public Task ForceRemoveAsync(CancellationToken cancellationToken)
    {
        ForceRemoved = true;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }
}
