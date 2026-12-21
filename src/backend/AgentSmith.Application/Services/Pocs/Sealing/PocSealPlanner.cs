using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Sealing;

/// <summary>
/// 2026-11-23-933dg: gathers what a PoC's seal is made of, refusing before anything is sealed — an unknown provider and
/// a secret variable whose stored value does not open (by name: sealing without it would deploy the PoC missing it).
/// 2026-12-01-3515a: no pull secret, so no registry and no credential is read here.
/// 2026-12-21-0b32: and the PoC's POC_GUARD_KEY (scope poc-guard:&lt;id&gt;) when it holds one, for the guard's Secret; a key
/// that does not open is refused the same way.
/// </summary>
public sealed class PocSealPlanner(IEnumerable<IPocSecretProvider> providers, IPocVariableValues values)
{
    public async Task<(PocSealPlan? Plan, string? Refusal)> PlanAsync(PocVariableSubject poc, PocTargetConfig target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(target);
        if (providers.FirstOrDefault(p => p.Name == target.Secrets.Provider) is not { } provider)
            return (null, $"{PocSecretsConfig.Key}.provider of target '{target.Name}' is '{target.Secrets.Provider}'; it must be "
                + $"'{PocSecretsConfig.SealedSecrets}', the one secret provider codeably writes so far.");
        var stored = await values.ReadAsync(poc.PocId, ct);
        if (stored.Unreadable.OrderBy(u => u.Key, StringComparer.Ordinal).FirstOrDefault() is { Key: { } name } unreadable)
            return (null, $"PoC variable {name} cannot be read: {unreadable.Value}; set it again.");
        var guard = await values.ReadGuardAsync(poc.PocId, ct);
        if (guard.Unreadable.FirstOrDefault() is { Key: { } key } broken)
            return (null, $"The guard's {key} of '{poc.Name}' cannot be read: {broken.Value}.");
        return (new PocSealPlan(provider, PocNamespace.For(poc.Name), target.Secrets.Scope, stored.Values) { Guard = guard.Values }, null);
    }
}
