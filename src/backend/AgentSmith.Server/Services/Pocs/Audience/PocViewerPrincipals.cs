using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Contracts;

namespace AgentSmith.Server.Services.Pocs.Audience;

/// <summary>2026-12-20-7534e: IPocViewerPrincipals over the PoC viewers.</summary>
internal sealed class PocViewerPrincipals(PocViewerRepository viewers) : IPocViewerPrincipals
{
    public Task<IReadOnlySet<string>> AmongAsync(IReadOnlyCollection<string> principals, CancellationToken ct) =>
        viewers.ViewersAmongAsync(principals, ct);
}
