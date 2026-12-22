using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-21-09b1a: a composition without a database keeps no scope Test, so a technical mail connection is never
/// found scoped there and serves no one.</summary>
public sealed class NoTechnicalMail : IConnectionScopeTests, IMailAppTokens
{
    public const string Why = "this installation has no database to keep a mailbox scope Test in";

    public Task<ConnectionScopeTestRecord?> LatestAsync(string connection, CancellationToken ct) =>
        Task.FromResult<ConnectionScopeTestRecord?>(null);

    public Task<bool> SaveAsync(ConnectionScopeTestRecord test, CancellationToken ct) => throw new InvalidOperationException(Why);

    public Task MarkUnrestrictedAsync(string connection, string fingerprint, CancellationToken ct) => Task.CompletedTask;

    public Task<DelegatedToken> AccessForAsync(McpServerEntity connection, CancellationToken ct) =>
        Task.FromResult(DelegatedToken.Refused($"Connection '{connection?.Id}' is a technical mail connection, and {Why}."));
}
