using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Variables;

/// <summary>2026-12-14-666cd: without a database no PoC holds a variable.</summary>
public sealed class NoPocVariableStates : IPocVariableStates
{
    public Task<IReadOnlyList<PocVariableState>> ReadAsync(long pocId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PocVariableState>>([]);
}
