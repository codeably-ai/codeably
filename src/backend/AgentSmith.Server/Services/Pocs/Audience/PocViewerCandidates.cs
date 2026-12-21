using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: the people a maker can list as a PoC's viewers — everyone the installation has seen sign in (observed
/// callers carry their sub and the name claim's value, no email), except its makers and the people it already lists. Someone
/// never seen is added by a typed email instead.
/// </summary>
internal sealed class PocViewerCandidates(IObservedCallerStore observed, ILogger<PocViewerCandidates> logger)
{
    public async Task<IReadOnlyList<PocViewerCandidate>> ListAsync(Poc poc, IReadOnlyList<PocViewer> viewers, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        ArgumentNullException.ThrowIfNull(viewers);
        return [.. (await ObservedAsync(ct))
            .Where(c => !poc.HasMaker(c.Subject) && !viewers.Any(v => v.Principal == c.Subject))
            .Select(c => new PocViewerCandidate(c.Subject, c.NameValue))
            .OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private async Task<IReadOnlyList<AgentSmith.Contracts.Models.Access.ObservedCaller>> ObservedAsync(CancellationToken ct)
    {
        try
        {
            return await observed.AllAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // An unreadable observation store lists nobody to pick; a typed email still adds a viewer.
            logger.LogWarning(ex, "The observed callers could not be read for the PoC viewer picker");
            return [];
        }
    }
}
