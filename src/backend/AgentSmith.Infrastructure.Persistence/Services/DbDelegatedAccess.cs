using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>
/// 2026-12-20-7534d: <see cref="IDelegatedAccess"/> over the DelegatedGrants and DelegatedConsents rows — a live grant of the
/// person over the connection, and their consent for this PoC; a grant alone serves no PoC. A scope per question, as every
/// PoC store asks: overlapping reads may share the scope they were started on.
/// </summary>
public sealed class DbDelegatedAccess(IServiceScopeFactory scopes) : IDelegatedAccess
{
    public async Task<string?> RefusalAsync(string principal, string connection, long pocId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var grant = await scope.ServiceProvider.GetRequiredService<DelegatedGrantRepository>().FindAsync(principal, connection, ct);
        if (grant is null || grant.State != DelegatedGrantStates.Live)
            return $"Connection '{connection}' reads with your own access, and you hold no live grant over it: connect it on Your connections.";
        return await scope.ServiceProvider.GetRequiredService<DelegatedConsentRepository>().HasAsync(principal, connection, pocId, ct)
            ? null
            : $"No consent: you did not allow PoC {pocId} to read connection '{connection}' with your access. Allow it when you sign in to the PoC, or on Your connections.";
    }
}
