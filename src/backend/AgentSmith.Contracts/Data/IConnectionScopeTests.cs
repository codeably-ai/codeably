namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-21-09b1a: the stored scope Tests, one per connection: the last one replaces the one before.</summary>
public interface IConnectionScopeTests
{
    Task<ConnectionScopeTestRecord?> LatestAsync(string connection, CancellationToken ct);

    /// <summary>Stores the Test; false when a concurrent Test of the same connection stored the connection's first row at
    /// the same moment (review fix 2026-12-21), so this one was not kept.</summary>
    Task<bool> SaveAsync(ConnectionScopeTestRecord test, CancellationToken ct);

    /// <summary>Marks the connection's Test unrestricted when it still holds <paramref name="fingerprint"/>: a token's roles
    /// turned tenant-wide after the Test.</summary>
    Task MarkUnrestrictedAsync(string connection, string fingerprint, CancellationToken ct);
}
