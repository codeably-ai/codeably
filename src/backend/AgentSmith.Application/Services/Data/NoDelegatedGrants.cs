using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534d: a composition without a database keeps no delegated grant or consent, so a delegated connection
/// serves no one there.</summary>
public sealed class NoDelegatedGrants : IDelegatedAccess, IDelegatedTokens
{
    public const string Why = "this installation has no database to keep delegated grants in";

    public Task<string?> RefusalAsync(string principal, string connection, long pocId, CancellationToken ct) =>
        Task.FromResult<string?>($"Connection '{connection}' is delegated, and {Why}.");

    public Task<DelegatedToken> AccessForAsync(string principal, McpServerEntity connection, CancellationToken ct) =>
        Task.FromResult(DelegatedToken.Refused($"Connection '{connection?.Id}' is delegated, and {Why}."));
}
