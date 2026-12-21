using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a: a PoC's POC_GUARD_KEY, minted once into its own scope (poc-guard:&lt;id&gt;) through SecretWrite and read
/// back on every later run — a key that changed would end every session its guard signed. A stored key that does not open
/// is refused rather than replaced.
/// </summary>
public sealed class PocGuardKeyStore(IPocVariableValues values, SecretWrite secrets, PocGuardKeys keys)
{
    public const string Actor = "poc-sign-in";

    /// <summary>The key, minted when the PoC holds none; or the sentence why not.</summary>
    public async Task<(string? Key, bool Minted, string? Refusal)> EnsureAsync(long pocId, string runId, CancellationToken ct)
    {
        var stored = await values.ReadGuardAsync(pocId, ct);
        if (stored.Unreadable.TryGetValue(PocGuardNames.GuardKey, out var why))
            return (null, false, $"its {PocGuardNames.GuardKey} cannot be read: {why}");
        if (stored.Values.TryGetValue(PocGuardNames.GuardKey, out var held)) return (held.Reveal(), false, null);
        var key = keys.Mint();
        var report = await secrets.RunAsync(new SecretWriteRequest(PocGuardNames.GuardKey, SecretWriteRequest.Set,
            new SecretInput(key), Actor, SecretScope.PocGuard(pocId)), runId, ct);
        return report.Written ? (key, true, null) : (null, false, report.Line);
    }
}
