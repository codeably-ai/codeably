using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Infrastructure.Persistence.Services.Secrets;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Server.Services.A2a;

/// <summary>
/// 2026-12-15-4d80c: <see cref="IA2aPushTargets"/> over the A2aPushConfigs rows and the secret vault, a scope per act. A
/// create saves the row first (its id keys the vault scope 'a2a-push:{id}'), then seals the credentials and the token
/// present, and commits all of it at once; a delete removes the two values and the row the same way. The one direct
/// vault write outside a run: a webhook is the caller's own delivery address for its own conversation. The cap is
/// counted before the insert, outside its transaction, so two creates of one caller racing may pass it by one; the
/// unique index holds a duplicate id.
/// </summary>
internal sealed class A2aPushTargets(IServiceScopeFactory scopes, A2aPushSecretValues values, MasterKeyRing keys) : IA2aPushTargets
{
    private static readonly string[] Names = [A2aPushSecretValues.Credentials, A2aPushSecretValues.Token];

    public string? Unavailable => StoredSecretRepository.UnavailableOf(keys);

    public Task<int> CountAsync(A2aPushOwner owner, CancellationToken ct) =>
        InScopeAsync(s => Rows(s).CountAsync(owner.SessionId, owner.Registrant, ct));

    public Task<A2aPushTarget?> FindAsync(A2aPushOwner owner, string configId, CancellationToken ct) =>
        InScopeAsync(async s => await Rows(s).FindAsync(owner.SessionId, owner.Registrant, configId, ct) is { } row ? Target(row) : null);

    public Task<IReadOnlyList<A2aPushTarget>> ListAsync(A2aPushOwner owner, CancellationToken ct) =>
        InScopeAsync<IReadOnlyList<A2aPushTarget>>(async s => [.. (await Rows(s).OfOwnerAsync(owner.SessionId, owner.Registrant, ct)).Select(Target)]);

    public async Task<A2aPushTarget> AddAsync(A2aPushTargetInput input, string setBy, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(input);
        await using var scope = scopes.CreateAsyncScope();
        try
        {
            return await AddAsync(scope, input, setBy, ct);
        }
        catch (DbUpdateException failed) when (scope.ServiceProvider.GetService<IUniqueViolationTranslator>()?.IsUniqueViolation(failed) == true)
        {
            throw new A2aPushConflictException(input.ConfigId, failed);
        }
    }

    public async Task<bool> DeleteAsync(A2aPushOwner owner, string configId, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        await using var scope = scopes.CreateAsyncScope();
        var (unitOfWork, vault) = (scope.ServiceProvider.GetRequiredService<IUnitOfWork>(), scope.ServiceProvider.GetRequiredService<ISecretVault>());
        if (await Rows(scope).FindAsync(owner.SessionId, owner.Registrant, configId, ct) is not { } row) return false;
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        foreach (var name in Names) await vault.DeleteAsync(SecretScope.A2aPush(row.Id), name, ct);
        await Rows(scope).DeleteAsync(row.Id, ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<A2aPushDelivery>> DeliveriesAsync(A2aPushOwner owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var rows = await InScopeAsync(s => Rows(s).OfOwnerAsync(owner.SessionId, owner.Registrant, ct));
        var opened = await values.ReadAsync([.. rows.Select(r => r.Id)], ct);
        return [.. rows.Select(row => Delivery(row, opened.GetValueOrDefault(row.Id)))];
    }

    private static async Task<A2aPushTarget> AddAsync(AsyncServiceScope scope, A2aPushTargetInput input, string setBy, CancellationToken ct)
    {
        var (unitOfWork, vault) = (scope.ServiceProvider.GetRequiredService<IUnitOfWork>(), scope.ServiceProvider.GetRequiredService<ISecretVault>());
        await using var transaction = await unitOfWork.BeginTransactionAsync(ct);
        var row = await Rows(scope).AddAsync(new A2aPushConfig
        {
            ConfigId = input.ConfigId, SessionId = input.SessionId, DialogId = input.DialogId, Url = input.Url,
            AuthScheme = input.Scheme, Registrant = input.Registrant,
        }, ct);
        if (input.Credentials is { } credentials) await vault.SetAsync(SecretScope.A2aPush(row.Id), Names[0], credentials, setBy, ct);
        if (input.Token is { } token) await vault.SetAsync(SecretScope.A2aPush(row.Id), Names[1], token, setBy, ct);
        await transaction.CommitAsync(ct);
        return Target(row);
    }

    // The Authorization value only from stored credentials; a scheme whose credentials are not there is not posted to.
    private static A2aPushDelivery Delivery(A2aPushConfig row, A2aPushSecrets? secrets) => new(row.ConfigId, row.Url,
        secrets?.Credentials is { } credentials ? new SecretInput($"{row.AuthScheme} {credentials.Reveal()}") : null,
        secrets?.Token,
        secrets?.Unreadable ?? (row.AuthScheme is not null && secrets?.Credentials is null
            ? $"its {row.AuthScheme} credentials are not stored, so it would go out without its Authorization" : null));

    private static A2aPushTarget Target(A2aPushConfig row) => new(row.ConfigId, row.DialogId, row.Url, row.AuthScheme);

    private static A2aPushConfigRepository Rows(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<A2aPushConfigRepository>();

    private async Task<T> InScopeAsync<T>(Func<AsyncServiceScope, Task<T>> read)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await read(scope);
    }
}
