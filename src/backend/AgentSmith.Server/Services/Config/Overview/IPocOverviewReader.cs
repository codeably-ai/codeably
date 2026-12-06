using System.Security.Claims;
using AgentSmith.Server.Models.ConfigOverview;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>2026-12-06-6e96a: the overview's PoC section — the PoCs the caller sees; null while the pocs switch is off.</summary>
public interface IPocOverviewReader
{
    Task<IReadOnlyList<PocOverviewView>?> ReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken);
}
