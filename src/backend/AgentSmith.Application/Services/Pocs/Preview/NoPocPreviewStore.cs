using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: without a database no Poc row exists, so no preview either.</summary>
public sealed class NoPocPreviewStore : IPocPreviewStore
{
    public Task<PocPreviewSubject?> ReadAsync(long pocId, CancellationToken ct) => Task.FromResult<PocPreviewSubject?>(null);

    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) =>
        Task.FromResult<string?>(null);

    public Task RecordAsync(long pocId, string state, string? templateVersion, CancellationToken ct) => Task.CompletedTask;

    public Task RecordRenderedAsync(long pocId, string rendered, CancellationToken ct) => Task.CompletedTask;

    public Task TouchAsync(long pocId, CancellationToken ct) => Task.CompletedTask;

    public Task<string?> ClaimForRunAsync(long pocId, string runId, TimeSpan staleAfter, CancellationToken ct) => Task.FromResult<string?>(null);

    public Task ForgetAsync(long pocId, CancellationToken ct) => Task.CompletedTask;
}
