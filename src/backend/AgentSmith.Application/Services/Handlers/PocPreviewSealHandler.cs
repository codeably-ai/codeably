using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Sealing;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3e: seals the preview's own secrets — POC_SYNC_TOKEN, POC_VIEW_KEY and the preview schema's connection
/// (<see cref="PocPreviewSecrets"/>) — as SealedSecret poc-secrets in the preview's namespace, under the target's scope,
/// for the commit (ContextKeys.PocPreviewSeal). Every wake seals afresh: the preview keeps no seal fingerprint.
/// </summary>
public sealed class PocPreviewSealHandler(
    PocPreviewRun run, PocPreviewSecrets secrets, IEnumerable<IPocSecretProvider> providers, PocSealer sealer, PocPreviewEnv env,
    PocsConfigSource config, PocPreviewFailure failure) : ICommandHandler<PocPreviewSealContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPreviewSealContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, cancellationToken);
        if (poc is null || target is null) return CommandResult.Fail(refused!);
        if (!context.Pipeline.TryGet<PocPreviewPlan>(ContextKeys.PocPreviewPlan, out var plan) || plan is null)
            return await failure.FailAsync(poc.PocId, true, $"The preview of '{poc.Name}' is not sealed: PocPreviewRender did not run first.", cancellationToken);
        if (providers.FirstOrDefault(p => p.Name == target.Secrets.Provider) is not { } provider)
            return await failure.FailAsync(poc.PocId, true, $"{PocSecretsConfig.Key}.provider of target '{target.Name}' is '{target.Secrets.Provider}'; "
                + $"the preview's secrets are sealed with '{PocSecretsConfig.SealedSecrets}'.", cancellationToken);
        var runId = context.Pipeline.TryGet<string>(ContextKeys.RunId, out var id) ? id ?? string.Empty : string.Empty;
        var (values, unwritten) = await secrets.EnsureAsync(poc, target, runId, cancellationToken);
        if (values is null) return await failure.FailAsync(poc.PocId, true, $"The preview of '{poc.Name}' is not sealed: {unwritten}.", cancellationToken);
        var plain = PocPlainVariables.ToJson(env.For(poc, target, plan, config.Current().Preview));
        var subject = new PocVariableSubject(poc.PocId, poc.Name, string.Empty, poc.Target, null, plain);
        var (result, unsealed) = sealer.Seal(new PocSealPlan(provider, plan.Namespace, target.Secrets.Scope, values), subject, target);
        if (result is null) return await failure.FailAsync(poc.PocId, true, $"The preview of '{poc.Name}' is not sealed: {unsealed}", cancellationToken);
        context.Pipeline.Set(ContextKeys.PocPreviewSeal, result);
        return CommandResult.Ok($"The preview of '{poc.Name}' has {values.Count} secret(s) sealed into {plan.Namespace} "
            + $"({string.Join(", ", values.Keys.Order(StringComparer.Ordinal))}); nothing is committed before the preview commit.");
    }
}
