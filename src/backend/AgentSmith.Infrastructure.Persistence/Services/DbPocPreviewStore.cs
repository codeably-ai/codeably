using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-07-77d3e: IPocPreviewStore, a scope per operation over the scoped repository — the DbPocGitOpsStore
/// pattern.</summary>
public sealed class DbPocPreviewStore(IServiceScopeFactory scopeFactory) : IPocPreviewStore
{
    public Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) => With(r => r.ReadAsync(pocId, ct));

    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) =>
        With(r => r.HolderAsync(target, address, key, self, ct));

    public Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct) =>
        With(async r => { await r.RecordAsync(pocId, state, templateVersion, ct); return true; });

    public Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct) =>
        With(async r => { await r.RecordRenderedAsync(pocId, rendered, ct); return true; });

    public Task TouchAsync(long pocId, CancellationToken ct) => With(async r => { await r.TouchAsync(pocId, ct); return true; });

    public Task ForgetAsync(long pocId, CancellationToken ct) => With(async r => { await r.ForgetAsync(pocId, ct); return true; });

    public async Task<string?> ClaimForRunAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PocPreviewGateRepository>().TakeOverAsync(pocId, runId, staleAfter, ct);
    }

    private async Task<T> With<T>(Func<PocPreviewRepository, Task<T>> work)
    {
        using var scope = scopeFactory.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<PocPreviewRepository>());
    }
}
