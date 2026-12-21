using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;

namespace AgentSmith.Server.Services.Connections.Delegated;

/// <summary>
/// 2026-12-20-7534d: the delegated grants, their consents and their refresh tokens, each act on a scope of its own — the
/// rows through their repositories, the token in the vault under SecretScope.Delegated(grant id). A grant made live and its
/// token are saved in one transaction; a grant is deleted with its consents and its token.
/// </summary>
internal sealed class DelegatedGrantStore(IServiceScopeFactory scopes)
{
    public Task<DelegatedGrant?> FindAsync(string principal, string connection, CancellationToken ct) =>
        InScopeAsync(s => Grants(s).FindAsync(principal, connection, ct));

    public Task<DelegatedGrant?> FindAsync(long id, CancellationToken ct) => InScopeAsync(s => Grants(s).FindAsync(id, ct));

    public Task<IReadOnlyList<DelegatedGrant>> OfAsync(string principal, CancellationToken ct) => InScopeAsync(s => Grants(s).OfAsync(principal, ct));

    public Task<IReadOnlyList<DelegatedConsent>> ConsentsOfAsync(string principal, CancellationToken ct) =>
        InScopeAsync(s => Consents(s).OfAsync(principal, ct));

    /// <summary>Makes the grant live and stores its refresh token; its id, or null with why the vault cannot keep it.</summary>
    public async Task<(long? Id, string? Problem)> LiveAsync(
        string principal, string connection, string grantedScopes, long atTicks, SecretInput refreshToken, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var vault = scope.ServiceProvider.GetRequiredService<ISecretVault>();
        if (vault.Unavailable is { } problem) return (null, problem);
        await using var transaction = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().BeginTransactionAsync(ct);
        var id = await Grants(scope).LiveAsync(principal, connection, grantedScopes, atTicks, ct);
        await vault.SetAsync(SecretScope.Delegated(id), DelegatedSecretValues.RefreshToken, refreshToken, principal, ct);
        await transaction.CommitAsync(ct);
        return (id, null);
    }

    /// <summary>Replaces the grant's refresh token with the one the authority rotated to.</summary>
    public Task StoreRefreshAsync(long grantId, SecretInput refreshToken, string by, CancellationToken ct) =>
        InScopeAsync(s => s.ServiceProvider.GetRequiredService<ISecretVault>()
            .SetAsync(SecretScope.Delegated(grantId), DelegatedSecretValues.RefreshToken, refreshToken, by, ct));

    public Task MarkExpiredAsync(long grantId, CancellationToken ct) => InScopeAsync(s => Grants(s).MarkExpiredAsync(grantId, ct));

    public Task TouchAsync(long grantId, long atTicks, CancellationToken ct) => InScopeAsync(s => Grants(s).TouchAsync(grantId, atTicks, ct));

    /// <summary>Deletes the grant, every consent of its person over its connection, and its refresh token.</summary>
    public async Task DeleteAsync(DelegatedGrant grant, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(grant);
        await using var scope = scopes.CreateAsyncScope();
        await Grants(scope).DeleteAsync(grant, ct);
        await scope.ServiceProvider.GetRequiredService<ISecretVault>().DeleteAsync(SecretScope.Delegated(grant.Id), DelegatedSecretValues.RefreshToken, ct);
    }

    public Task<bool> HasConsentAsync(string principal, string connection, long pocId, CancellationToken ct) =>
        InScopeAsync(s => Consents(s).HasAsync(principal, connection, pocId, ct));

    public Task AddConsentAsync(string principal, string connection, long pocId, long atTicks, CancellationToken ct) =>
        InScopeAsync(s => Consents(s).AddAsync(principal, connection, pocId, atTicks, ct));

    public Task<bool> RemoveConsentAsync(string principal, string connection, long pocId, CancellationToken ct) =>
        InScopeAsync(s => Consents(s).RemoveAsync(principal, connection, pocId, ct));

    private static DelegatedGrantRepository Grants(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<DelegatedGrantRepository>();

    private static DelegatedConsentRepository Consents(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<DelegatedConsentRepository>();

    private async Task<T> InScopeAsync<T>(Func<AsyncServiceScope, Task<T>> act)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await act(scope);
    }

    private async Task InScopeAsync(Func<AsyncServiceScope, Task> act)
    {
        await using var scope = scopes.CreateAsyncScope();
        await act(scope);
    }
}
