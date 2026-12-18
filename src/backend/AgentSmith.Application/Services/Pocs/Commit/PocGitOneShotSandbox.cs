using AgentSmith.Contracts.Sandbox;
using AgentSmith.Sandbox.Wire;

namespace AgentSmith.Application.Services.Pocs.Commit;

/// <summary>
/// 2026-12-17-3524a: a PoC git sandbox of one operation, removed without the shutdown grace when it ends — git has nothing
/// left in flight once the operation returns, so the flat ten seconds protected nothing. A backend that cannot remove
/// without the grace disposes as it always did.
/// </summary>
public sealed class PocGitOneShotSandbox(ISandbox inner) : ISandbox, ISandboxWrapper
{
    public ISandbox Inner => inner;

    public string JobId => inner.JobId;

    public Task<StepResult> RunStepAsync(Step step, IProgress<StepEvent>? progress, CancellationToken cancellationToken) =>
        inner.RunStepAsync(step, progress, cancellationToken);

    public ValueTask DisposeAsync() =>
        inner is ISandboxForceRemoval removal ? new ValueTask(removal.ForceRemoveAsync(CancellationToken.None)) : inner.DisposeAsync();
}
