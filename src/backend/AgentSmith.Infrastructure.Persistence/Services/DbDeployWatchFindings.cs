using System.Text.Json;
using AgentSmith.Contracts.Deployment;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-20-7534i: keeps a deploy watch's finding on its deploy record, in a scope of its own.</summary>
public sealed class DbDeployWatchFindings(IServiceScopeFactory scopes) : IDeployWatchFindings
{
    public async Task SaveAsync(string deployRunId, DeployWatchFinding finding, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        await new DeployWatchRepository(scope.ServiceProvider.GetRequiredService<IUnitOfWork>())
            .SaveFindingAsync(deployRunId, JsonSerializer.Serialize(finding), ct);
    }
}
