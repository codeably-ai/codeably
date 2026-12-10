using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Rollout;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3e: follows a woken preview until it answers (<see cref="PocPreviewFollow"/>) and records it awake; after
/// pocs.preview.wake_deadline_seconds the wake fails with that sentence and the preview is left failed, for the sleeper.
/// 2026-12-10-0bcea: it records the preview syncing, not awake — PocPreviewSync makes it awake once the app answers.
/// </summary>
public sealed class PocPreviewFollowHandler(
    PocPreviewRun run, PocPreviewFollow follow, IPocPreviewStore store, PocsConfigSource config, PocPreviewFailure failure, PocArgoParents parents,
    ILogger<PocPreviewFollowHandler> logger) : ICommandHandler<PocPreviewFollowContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPreviewFollowContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, cancellationToken);
        if (poc is null || target is null) return CommandResult.Fail(refused!);
        if (!context.Pipeline.TryGet<PocPreviewPlan>(ContextKeys.PocPreviewPlan, out var plan) || plan is null)
            return await failure.FailAsync(poc.PocId, true, $"The preview of '{poc.Name}' cannot be followed: PocPreviewRender did not run first.", cancellationToken);
        var checksum = context.Pipeline.TryGet<PocSealResult>(ContextKeys.PocPreviewSeal, out var seal) ? seal?.VariablesChecksum : null;
        try
        {
            var (ready, sentence) = await follow.WaitAsync(
                context.Pipeline, poc, target, plan, checksum, config.Current(), parents.Of(config.All(), target), cancellationToken);
            if (!ready) return await failure.FailAsync(poc.PocId, true, sentence, cancellationToken);
            await store.RecordAsync(poc.PocId, PocPreviewStates.Syncing, null, cancellationToken);
            await store.TouchAsync(poc.PocId, cancellationToken);
            return CommandResult.Ok(sentence);
        }
        catch (ArgoCdException ex)
        {
            logger.LogWarning(ex, "The preview follow of PoC {PocId} was refused by Argo CD", poc.PocId);
            return await failure.FailAsync(poc.PocId, true, $"The preview of '{poc.Name}' could not be followed: {ex.Message}.", cancellationToken);
        }
    }
}
