using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Application.Services.Pocs.Sealing;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3e: seals the preview's own secrets — POC_SYNC_TOKEN, POC_VIEW_KEY and the preview schema's connection
/// (<see cref="PocPreviewSecrets"/>) — as SealedSecret poc-secrets in the preview's namespace, under the target's scope,
/// for the commit (ContextKeys.PocPreviewSeal). Every wake seals afresh: the preview keeps no seal fingerprint.
/// 2026-12-14-666cd: the PoC's own secrets are sealed beside them (<see cref="PocPreviewAppSecrets"/>; an unreadable one
/// fails the wake naming it) and its plain variables join poc-config; the PoC secret names and the variables stamp go to the
/// commit (ContextKeys.PocPreviewVariables). 2026-12-20-7534j: a ticket branch preview seals its own two alone.
/// </summary>
public sealed class PocPreviewSealHandler(
    PocPreviewRun run, PocPreviewSecrets secrets, IEnumerable<IPocSecretProvider> providers, PocSealer sealer, PocPreviewEnv env,
    PocsConfigSource config, PocPreviewFailure failure, PocPreviewAppSecrets appSecrets, PocVariablesStamp stamp)
    : ICommandHandler<PocPreviewSealContext>
{
    public async Task<CommandResult> ExecuteAsync(PocPreviewSealContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var (poc, target, refused) = await run.ResolveAsync(context.Seeds, cancellationToken);
        if (poc is null || target is null) return CommandResult.Fail(refused!);
        if (!context.Pipeline.TryGet<PocPreviewPlan>(ContextKeys.PocPreviewPlan, out var plan) || plan is null)
            return await failure.FailAsync(poc.Id, true, $"The preview of '{poc.Name}' is not sealed: PocPreviewRender did not run first.", cancellationToken);
        if (providers.FirstOrDefault(p => p.Name == target.Secrets.Provider) is not { } provider)
            return await failure.FailAsync(poc.Id, true, $"{PocSecretsConfig.Key}.provider of target '{target.Name}' is '{target.Secrets.Provider}'; "
                + $"the preview's secrets are sealed with '{PocSecretsConfig.SealedSecrets}'.", cancellationToken);
        var runId = context.Pipeline.TryGet<string>(ContextKeys.RunId, out var id) ? id ?? string.Empty : string.Empty;
        var (values, app, unsealable) = await ValuesAsync(poc, target, runId, cancellationToken);
        if (values is null) return await failure.FailAsync(poc.Id, true, $"The preview of '{poc.Name}' is not sealed: {unsealable}.", cancellationToken);
        var plain = PocPlainVariables.ToJson(env.For(poc, target, plan, config.Current().Preview));
        var subject = new PocVariableSubject(poc.PocId ?? 0, poc.Name, string.Empty, poc.Target, null, plain);
        var (result, unsealed) = sealer.Seal(new PocSealPlan(provider, plan.Namespace, target.Secrets.Scope, values), subject, target);
        if (result is null) return await failure.FailAsync(poc.Id, true, $"The preview of '{poc.Name}' is not sealed: {unsealed}", cancellationToken);
        context.Pipeline.Set(ContextKeys.PocPreviewSeal, result);
        context.Pipeline.Set(ContextKeys.PocPreviewVariables, app);
        return CommandResult.Ok($"The preview of '{poc.Name}' has {values.Count} secret(s) sealed into {plan.Namespace} "
            + $"({string.Join(", ", values.Keys.Order(StringComparer.Ordinal))}); nothing is committed before the preview commit.");
    }

    // The preview's own secrets, then the PoC's beside them; the stamp is taken first, so a write in between leaves the
    // render stale rather than marked current. 2026-12-20-7534j: a ticket branch preview has no PoC: its own secrets alone,
    // no stamp.
    private async Task<(IReadOnlyDictionary<string, SecretInput>?, PocPreviewVariables?, string?)> ValuesAsync(
        PocPreviewSubject poc, PocTargetConfig target, string runId, CancellationToken ct)
    {
        var variables = poc.PocId is { } pocId ? await stamp.OfAsync(pocId, ct) : string.Empty;
        var (own, unwritten) = await secrets.EnsureAsync(poc, target, runId, ct);
        if (own is null) return (null, null, unwritten);
        if (poc.PocId is null) return (own, new PocPreviewVariables([], variables), null);
        var (values, app, unreadable) = await appSecrets.MergeAsync(poc.PocId.Value, own, ct);
        return values is null ? (null, null, unreadable) : (values, new PocPreviewVariables(app, variables), null);
    }
}
