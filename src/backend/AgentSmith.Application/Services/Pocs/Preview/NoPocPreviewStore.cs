using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: without a database no Poc row exists, so no preview either; 2026-12-20-7534j: nor a ticket's.</summary>
public sealed class NoPocPreviewStore : IPocPreviewStore
{
    public Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) => Task.FromResult<PocPreviewSubject?>(null);

    public Task<PocPreviewSubject?> ReadAsync(PreviewId previewId, CancellationToken ct) => Task.FromResult<PocPreviewSubject?>(null);

    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) =>
        Task.FromResult<string?>(null);

    public Task<string?> KeyHolderAsync(string target, string name, string address, PreviewId self, CancellationToken ct) =>
        Task.FromResult<string?>(null);

    public Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct) => Task.CompletedTask;

    public Task RecordAsync(PreviewId previewId, string state, string? templateVersion, CancellationToken ct) => Task.CompletedTask;

    public Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct) => Task.CompletedTask;

    public Task RecordRenderedAsync(PreviewId previewId, string rendered, CancellationToken ct) => Task.CompletedTask;

    public Task TouchAsync(long pocId, CancellationToken ct) => Task.CompletedTask;

    public Task TouchAsync(PreviewId previewId, CancellationToken ct) => Task.CompletedTask;

    public Task<string?> ClaimForRunAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct) => Task.FromResult<string?>(null);

    public Task ForgetAsync(long pocId, CancellationToken ct) => Task.CompletedTask;

    public Task<IReadOnlyList<BranchPreview>> BranchesAsync(string project, CancellationToken ct) => Task.FromResult<IReadOnlyList<BranchPreview>>([]);

    public Task<string?> ClaimForRunAsync(PreviewId previewId, string runId, TimeSpan staleAfter, CancellationToken ct) => Task.FromResult<string?>(null);

    public Task DeleteAsync(PreviewId previewId, CancellationToken ct) => Task.CompletedTask;
}
