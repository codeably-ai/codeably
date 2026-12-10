using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Providers;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: waits for a woken preview to answer, at most pocs.preview.wake_deadline_seconds. With Argo CD it
/// refreshes the Application poc-&lt;key&gt;-preview and reads it as a PoC's follow reads poc-&lt;key&gt; (<see cref="PocRolloutWatch"/>):
/// ready when its Deployment runs the dev image with the seal's checksum and reports ready replicas. A first wake waits
/// for the parent app to create the Application (its poll, or at once with the GitOps repo's webhook). Without Argo CD,
/// or when Argo CD refuses the token, it is ready when https://&lt;preview-host&gt;/healthz answers (<see cref="PocAddressWatch"/>).
/// </summary>
public sealed class PocPreviewFollow(
    IArgoCdClientFactory argos, PocRolloutWatch watch, PocAddressWatch address, TimeProvider clock, ILogger<PocPreviewFollow> logger)
{
    public async Task<(bool Ready, string Sentence)> WaitAsync(
        PipelineContext pipeline, PocPreviewSubject poc, PocTargetConfig target, PocPreviewPlan plan, string? checksum, PocsConfig pocs,
        ArgoParentHint? parent, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(pocs);
        var deadline = pocs.Preview.WakeDeadlineSeconds;
        var budget = new PocRolloutBudget(clock.GetUtcNow().AddSeconds(deadline), $"{PocPreviewConfig.WakeDeadlineSecondsKey} ({deadline} s)");
        if (target.Argo is not { IsConnected: true } argo) return await AddressAsync(pipeline, plan, pocs, budget, ct);
        var expected = new PocRolloutExpected(PocPreviewNames.Application(poc.Name), false, plan.Registry, plan.Repository, plan.Digest, plan.Replicas, checksum)
        {
            Parent = parent, // 2026-12-10-0bcea
        };
        try
        {
            var (reading, late) = await watch.WatchAsync(pipeline, argos.Create(argo), expected, budget, pocs.Rollout.PollSeconds, ct);
            if (reading.Kind == PocRolloutReadingKind.Settled) return (true, $"The preview {expected.Application} is ready at https://{plan.Host}: {reading.Line}.");
            return (false, late
                ? $"The preview {expected.Application} did not come up within {budget.Bound}: {reading.Line}."
                : $"The preview {expected.Application} failed: {reading.Message ?? reading.Line}.");
        }
        catch (ArgoCdException ex) when (ex.IsRefusal)
        {
            logger.LogWarning(ex, "Argo CD refused the preview follow of PoC {PocId}; its address is asked instead", poc.PocId);
            return await AddressAsync(pipeline, plan, pocs, budget, ct);
        }
    }

    private async Task<(bool, string)> AddressAsync(
        PipelineContext pipeline, PocPreviewPlan plan, PocsConfig pocs, PocRolloutBudget budget, CancellationToken ct)
    {
        var rollout = new PocRolloutConfig { PollSeconds = pocs.Rollout.PollSeconds, AddressWaitSeconds = pocs.Preview.WakeDeadlineSeconds };
        var check = await address.WatchAsync(pipeline, plan.Host, PocPreviewCommit.Readiness, rollout, budget, ct);
        return check.Confirmed is not null
            ? (true, $"The preview answers at https://{plan.Host}: {check.Sentence}.")
            : (false, $"The preview did not come up within {budget.Bound}: {check.Sentence}.");
    }
}
