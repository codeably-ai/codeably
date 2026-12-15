using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services.Secrets;

/// <summary>
/// 2026-12-15-4d80c: the a2a-push rows opened, for a push delivery only — each config's credentials and token, or why one
/// of them does not open, by the rule <see cref="PocSecretValues"/> opens a PoC's with
/// (<see cref="StoredSecretOpener"/>). A config with an unopenable value is not posted
/// to: it would go out without its Authorization. A scope per question.
/// </summary>
public sealed class A2aPushSecretValues(IServiceScopeFactory scopes, MasterKeyRing keys, SecretEnvelope envelope)
{
    public const string Credentials = "credentials";
    public const string Token = "token";

    /// <summary>The opened values of these config rows, by row id; a row with no value stored is absent.</summary>
    public async Task<IReadOnlyDictionary<long, A2aPushSecrets>> ReadAsync(IReadOnlyCollection<long> configRowIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(configRowIds);
        var texts = configRowIds.Select(id => SecretScope.A2aPush(id).Text).ToList();
        await using var scope = scopes.CreateAsyncScope();
        var rows = await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().Set<StoredSecret>().AsNoTracking()
            .Where(s => texts.Contains(s.Scope)).ToListAsync(ct);
        return rows.GroupBy(r => r.Scope, StringComparer.Ordinal)
            .ToDictionary(g => SecretScope.Parse(g.Key)!.A2aPushConfigId!.Value, g => Secrets(g.ToList()));
    }

    private A2aPushSecrets Secrets(IReadOnlyList<StoredSecret> rows)
    {
        var (credentials, token, unreadable) = ((SecretInput?)null, (SecretInput?)null, (string?)null);
        foreach (var row in rows)
        {
            var value = StoredSecretOpener.Open(keys, envelope, row, out var reason, out _);
            if (value is null) unreadable ??= $"its {row.Name} did not open: {reason}";
            else if (row.Name == Credentials) credentials = new SecretInput(value);
            else if (row.Name == Token) token = new SecretInput(value);
        }
        return new A2aPushSecrets(credentials, token, unreadable);
    }
}

/// <summary>2026-12-15-4d80c: one push config's opened values; <see cref="Unreadable"/> says why one did not open.</summary>
public sealed record A2aPushSecrets(SecretInput? Credentials, SecretInput? Token, string? Unreadable);
