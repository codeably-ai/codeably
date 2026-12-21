namespace AgentSmith.Contracts.Pocs;

/// <summary>2026-11-23-933dg: the names of a PoC's objects in its namespace — the sealed secret variables and the plain
/// variables' ConfigMap. The c81e series renders from these only. 2026-12-01-3515a: no pull secret.</summary>
public static class PocSecretNames
{
    public const string Secrets = "poc-secrets";
    public const string Config = "poc-config";

    /// <summary>2026-12-21-0b32: the guard's own Secret — POC_GUARD_KEY alone, mounted only into the guard container.</summary>
    public const string Guard = "poc-guard";
}
