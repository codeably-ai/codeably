using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Sealing;

/// <summary>2026-11-23-933dg: what one PoC's seal is made of — the provider, the namespace and its secret variables.
/// 2026-12-01-3515a: no pull secret; the cluster pulls by itself. 2026-12-01-6f93: and the target's scope.
/// 2026-12-21-0b32: and the guard's POC_GUARD_KEY, sealed into its own Secret poc-guard; it joins the fingerprint under
/// '<see cref="PocSecretNames.Guard"/>:&lt;name&gt;', a name no variable can have.</summary>
public sealed record PocSealPlan(
    IPocSecretProvider Provider, string Namespace, string Scope, IReadOnlyDictionary<string, SecretInput> Secrets)
{
    public IReadOnlyDictionary<string, SecretInput> Guard { get; init; } = new Dictionary<string, SecretInput>();

    public bool HasAnything => Secrets.Count > 0 || Guard.Count > 0;

    public PocSealInputs Inputs(string certificateFingerprint) => new(Provider.Name, certificateFingerprint, Namespace, Scope,
        Guard.Count == 0 ? Secrets
            : Secrets.Concat(Guard.Select(g => KeyValuePair.Create($"{PocSecretNames.Guard}:{g.Key}", g.Value))).ToDictionary(StringComparer.Ordinal));
}
