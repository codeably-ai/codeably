using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-20-7534c: a PoC's assigned connection names from its PocConnections rows, a scope per question — PoC
/// runs that overlap may share the scope they were started on.</summary>
public sealed class DbAssignedConnections(IServiceScopeFactory scopes) : IAssignedConnections
{
    public async Task<IReadOnlyList<string>> ForPocAsync(long pocId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PocConnectionRepository>().AssignedAsync(pocId, ct);
    }
}
