using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: a composition without a database holds no PoC, so no audience.</summary>
public sealed class NoPocAudienceStore : IPocAudienceStore
{
    public Task<PocAudience?> ReadAsync(long pocId, CancellationToken ct) => Task.FromResult<PocAudience?>(null);
}
