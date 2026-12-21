using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Infrastructure.Persistence.Services;

/// <summary>2026-12-07-77d3e: IPocPreviewStore, a scope per operation over the scoped repository — the DbPocGitOpsStore
/// pattern. 2026-12-20-7534j: the PreviewId-keyed members beside the PoC-keyed ones; who holds a place is asked of
/// <see cref="PreviewPlaceRepository"/>. 2026-12-21-5fc2: a branch preview's removal lists, claims and deletes rows.</summary>
public sealed class DbPocPreviewStore(IServiceScopeFactory scopeFactory) : IPocPreviewStore
{
    public Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) => With(r => r.ReadAsync(pocId, ct));

    public Task<PocPreviewSubject?> ReadAsync(PreviewId previewId, CancellationToken ct) => With(r => r.ReadAsync(previewId, ct));

    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) =>
        Places(r => r.HolderAsync(target, address, key, self, ct));

    public Task<string?> KeyHolderAsync(string target, string name, string address, PreviewId self, CancellationToken ct) =>
        Places(r => r.KeyHolderAsync(target, name, address, self, ct));

    public Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct) =>
        With(async r => { await r.RecordAsync(pocId, state, templateVersion, ct); return true; });

    public Task RecordAsync(PreviewId previewId, string state, string? templateVersion, CancellationToken ct) =>
        With(async r => { await r.RecordAsync(previewId, state, templateVersion, ct); return true; });

    public Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct) =>
        With(async r => { await r.RecordRenderedAsync(pocId, rendered, ct); return true; });

    public Task RecordRenderedAsync(PreviewId previewId, string rendered, CancellationToken ct) =>
        With(async r => { await r.RecordRenderedAsync(previewId, rendered, ct); return true; });

    public Task TouchAsync(long pocId, CancellationToken ct) => With(async r => { await r.TouchAsync(pocId, ct); return true; });

    public Task TouchAsync(PreviewId previewId, CancellationToken ct) => With(async r => { await r.TouchAsync(previewId, ct); return true; });

    public Task ForgetAsync(long pocId, CancellationToken ct) => With(async r => { await r.ForgetAsync(pocId, ct); return true; });

    public async Task<string?> ClaimForRunAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PocPreviewGateRepository>().TakeOverAsync(pocId, runId, staleAfter, ct);
    }

    public Task<IReadOnlyList<BranchPreview>> BranchesAsync(string project, CancellationToken ct) => Places(r => r.BranchesAsync(project, ct));

    public async Task<string?> ClaimForRunAsync(PreviewId previewId, string runId, TimeSpan staleAfter, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<PocPreviewGateRepository>().TakeOverAsync(previewId, runId, staleAfter, ct);
    }

    public Task DeleteAsync(PreviewId previewId, CancellationToken ct) => With(async r => { await r.DeleteAsync(previewId, ct); return true; });

    private async Task<T> With<T>(Func<PocPreviewRepository, Task<T>> work)
    {
        using var scope = scopeFactory.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<PocPreviewRepository>());
    }

    private async Task<T> Places<T>(Func<PreviewPlaceRepository, Task<T>> work)
    {
        using var scope = scopeFactory.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<PreviewPlaceRepository>());
    }
}
