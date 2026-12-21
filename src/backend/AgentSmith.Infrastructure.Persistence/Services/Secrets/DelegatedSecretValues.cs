using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Infrastructure.Persistence.Services.Secrets;

/// <summary>
/// 2026-12-20-7534d: a delegated grant's refresh token opened for its refresh, and nothing else — by the rule every scoped value
/// opens with (<see cref="StoredSecretOpener"/>). A token that does not open answers null and its reason is logged, never
/// the value. A scope per question.
/// </summary>
public sealed class DelegatedSecretValues(
    IServiceScopeFactory scopes, MasterKeyRing keys, SecretEnvelope envelope, ILogger<DelegatedSecretValues> logger)
{
    public const string RefreshToken = "refresh_token";

    public async Task<SecretInput?> RefreshTokenAsync(long grantId, CancellationToken ct)
    {
        var scopeText = SecretScope.Delegated(grantId).Text;
        await using var scope = scopes.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<StoredSecret>().AsNoTracking()
            .Where(s => s.Scope == scopeText).ToListAsync(ct);
        var row = rows.FirstOrDefault(r => r.Name == RefreshToken);
        if (row is null) return null;
        var value = StoredSecretOpener.Open(keys, envelope, row, out var reason, out var failure);
        if (value is null) logger.LogWarning(failure, "The refresh token of delegated grant {GrantId} does not open: {Reason}", grantId, reason);
        return value is null ? null : new SecretInput(value);
    }
}
