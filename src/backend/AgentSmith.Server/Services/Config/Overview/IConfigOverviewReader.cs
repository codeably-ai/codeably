using System.Security.Claims;
using AgentSmith.Server.Models.ConfigOverview;

namespace AgentSmith.Server.Services.Config.Overview;

/// <summary>2026-12-06-6e96a: GET /api/config/overview's answer for one caller.</summary>
public interface IConfigOverviewReader
{
    Task<ConfigOverviewView> ReadAsync(ClaimsPrincipal user, CancellationToken cancellationToken);
}
