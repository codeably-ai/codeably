using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Tests.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a build sandbox that records every step and answers it from a script — by default an empty
/// success; a Run step is answered by the first responder whose predicate holds.</summary>
internal sealed class RecordingBuildSandbox : IHoldableSandbox
{
    private readonly List<(Func<Step, bool> When, Func<Step, StepResult> Answer)> _responders = [];

    public List<Step> Steps { get; } = [];

    public bool Removed { get; private set; }

    public string JobId => "build-1";

    public RecordingBuildSandbox Answer(Func<Step, bool> when, string output, int exit = 0)
    {
        _responders.Add((when, step => new StepResult(StepResult.CurrentSchemaVersion, step.StepId, exit, false, 0, exit == 0 ? null : output, output)));
        return this;
    }

    public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken cancellationToken)
    {
        Steps.Add(step);
        var responder = _responders.FirstOrDefault(r => r.When(step));
        return Task.FromResult(responder.Answer is not null
            ? responder.Answer(step)
            : new StepResult(StepResult.CurrentSchemaVersion, step.StepId, 0, false, 0, null, string.Empty));
    }

    public Task ForceRemoveAsync(CancellationToken cancellationToken)
    {
        Removed = true;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
