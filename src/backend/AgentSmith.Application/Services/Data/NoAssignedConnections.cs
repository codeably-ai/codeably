using AgentSmith.Contracts.Data;

namespace AgentSmith.Application.Services.Data;

/// <summary>2026-12-20-7534c: a composition without a database has no PocConnections rows, so no PoC holds a connection.</summary>
public sealed class NoAssignedConnections : IAssignedConnections
{
    public Task<IReadOnlyList<string>> ForPocAsync(long pocId, CancellationToken ct) => Task.FromResult<IReadOnlyList<string>>([]);
}
