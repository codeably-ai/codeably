using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-14-666cd: IPocVariableStates in a scope of its own — the secrets' states from the vault under
/// SecretScope.Poc, the plain variables from the Poc row — ordered by name. The callers (the preview's wake launcher, a
/// build turn, the answer admission) live longer than one request scope.</summary>
public sealed class DbPocVariableStates(IServiceScopeFactory scopes, IPocVariableStore store) : IPocVariableStates
{
    public async Task<IReadOnlyList<PocVariableState>> ReadAsync(long pocId, CancellationToken ct)
    {
        if (await store.ReadAsync(pocId, ct) is not { } poc) return [];
        using var scope = scopes.CreateScope();
        var secrets = (await scope.ServiceProvider.GetRequiredService<ISecretVault>().StatesAsync(SecretScope.Poc(pocId), ct))
            .Select(s => new PocVariableState(s.Name, true, s.SetBy, s.SetAt, s.Readable));
        var plain = poc.Plain.Select(p => new PocVariableState(p.Name, false, p.SetBy, p.SetAt, true));
        return [.. secrets.Concat(plain).OrderBy(v => v.Name, StringComparer.Ordinal)];
    }
}
