using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: the answer until 2026-12-20-7534b's connection catalogue assigns connections to PoCs — no PoC has a
/// technical connection, so its frame and its privacy notice have nothing to enforce.
/// </summary>
public sealed class NoPocConnectionFrames : IPocConnectionFrames
{
    public Task<IReadOnlyList<PocConnectionFrame>> TechnicalAsync(long pocId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<PocConnectionFrame>>([]);
}
