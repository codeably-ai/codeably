using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>
/// 2026-12-21-09b1a: <see cref="IConnectionScopeTests"/> over the ConnectionScopeTests rows, a scope per question — one row
/// per connection, its lower-cased name the key; a new Test overwrites the last one.
/// </summary>
public sealed class DbConnectionScopeTests(IServiceScopeFactory scopes) : IConnectionScopeTests
{
    public async Task<ConnectionScopeTestRecord?> LatestAsync(string connection, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var key = Key(connection);
        var row = await Units(scope).Set<ConnectionScopeTest>().AsNoTracking().FirstOrDefaultAsync(t => t.Connection == key, ct);
        return row is null ? null : new ConnectionScopeTestRecord(row.Connection, row.Fingerprint, row.State, row.MailboxStatus,
            row.MailboxCode, row.ProbeStatus, row.ProbeCode, row.By, new DateTimeOffset(row.AtTicks, TimeSpan.Zero));
    }

    public async Task SaveAsync(ConnectionScopeTestRecord test, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(test);
        await using var scope = scopes.CreateAsyncScope();
        var units = Units(scope);
        var key = Key(test.Connection);
        var row = await units.Set<ConnectionScopeTest>().FirstOrDefaultAsync(t => t.Connection == key, ct)
            ?? units.Set<ConnectionScopeTest>().Add(new ConnectionScopeTest { Connection = key }).Entity;
        (row.Fingerprint, row.State, row.By, row.AtTicks) = (test.Fingerprint, test.State, test.By, test.At.UtcTicks);
        (row.MailboxStatus, row.MailboxCode, row.ProbeStatus, row.ProbeCode) = (test.MailboxStatus, test.MailboxCode, test.ProbeStatus, test.ProbeCode);
        await units.SaveChangesAsync(ct);
    }

    public async Task MarkUnrestrictedAsync(string connection, string fingerprint, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var key = Key(connection);
        await Units(scope).Set<ConnectionScopeTest>().Where(t => t.Connection == key && t.Fingerprint == fingerprint)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.State, ConnectionScopeStates.Unrestricted), ct);
    }

    private static IUnitOfWork Units(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

    private static string Key(string connection) => (connection ?? string.Empty).Trim().ToLowerInvariant();
}
