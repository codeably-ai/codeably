using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Sealing;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Exceptions;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3e: commits the preview's file to the target's GitOps repo (<see cref="PocPreviewCommit"/>). A wake commits
/// what PocPreviewSeal sealed; a sleep has no seal of its own and keeps the sealed documents the file holds. A settled sleep
/// commits nothing.
/// </summary>
public sealed class PocPreviewCommitHandler(
    PocPreviewRun run, PocTargetRepos repos, PocsConfigSource config, PocPreviewEnv env, PocPreviewCommit commit,
    PocPreviewFailure failure, PocPreviewRemoval removal, ILogger<PocPreviewCommitHandler> logger) : ICommandHandler<PocPreviewCommitContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPreviewCommitContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (PocPreviewRun.Settled(context.Pipeline)) return CommandResult.Ok("Nothing to commit: the preview was never committed.");
        if (PocPreviewRun.Removes(context.Pipeline)) return await removal.RemoveAsync(context, cancellationToken); // 2026-12-07-77d3f
        var wakes = PocPreviewRun.Wakes(context.Pipeline);
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, cancellationToken);
        if (poc is null || target is null) return CommandResult.Fail(refused!);
        if (!context.Pipeline.TryGet<PocPreviewPlan>(ContextKeys.PocPreviewPlan, out var plan) || plan is null)
            return await failure.FailAsync(poc.PocId, wakes, $"The preview of '{poc.Name}' is not committed: PocPreviewRender did not run first.", cancellationToken);
        var all = config.All();
        var (repo, noRepo) = repos.GitOps(all, target);
        if (repo is null) return await failure.FailAsync(poc.PocId, wakes, $"The preview of '{poc.Name}' is not committed: {noRepo}.", cancellationToken);
        var plain = env.For(poc, target, plan, all.Pocs.Preview);
        var seal = Seal(context.Pipeline, wakes, plain);
        if (seal is null) return await failure.FailAsync(poc.PocId, wakes, $"The preview of '{poc.Name}' is not committed: PocPreviewSeal did not run first.", cancellationToken);
        try
        {
            return await commit.RunAsync(new PocPreviewCommitJob(poc, target, repo, plan, seal, plain, all.Pocs.Preview, all.Pocs.Gitops,
                Variables(context.Pipeline, wakes)), cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException or MissingCredentialException)
        {
            logger.LogWarning(ex, "The preview commit of PoC {PocId} failed", poc.PocId);
            return await failure.FailAsync(poc.PocId, wakes, $"The preview of '{poc.Name}' was not committed: {ex.Message}", cancellationToken);
        }
    }

    // 2026-12-14-666cd: a wake's seal names the PoC secrets the app reads; a sleep runs no app.
    private static PocPreviewVariables? Variables(PipelineContext pipeline, bool wakes) =>
        wakes && pipeline.TryGet<PocPreviewVariables>(ContextKeys.PocPreviewVariables, out var variables) ? variables : null;

    // A sleep seals nothing: it keeps the one sealed document poc-secrets the file holds.
    private static PocSealResult? Seal(PipelineContext pipeline, bool wakes, IReadOnlyList<PocPlainVariable> plain)
    {
        if (wakes) return pipeline.TryGet<PocSealResult>(ContextKeys.PocPreviewSeal, out var sealedNow) ? sealedNow : null;
        return new PocSealResult(true, [], null, PocVariablesChecksum.Of(null, [], plain))
        {
            HasSecrets = true, NeededFiles = [PocSecretNames.Secrets],
        };
    }
}
