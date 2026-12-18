using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Keeper;

/// <summary>2026-12-17-3524a: the marks of a composition with no shared store and no reaper — nothing is marked or live.</summary>
public sealed class NoPocGitKeeperMarks : IPocGitKeeperMarks
{
    public Task MarkAsync(string jobId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task ClearAsync(string jobId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<IReadOnlySet<string>> LiveAsync(IReadOnlyCollection<string> jobIds, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlySet<string>>(new HashSet<string>(StringComparer.Ordinal));
}
