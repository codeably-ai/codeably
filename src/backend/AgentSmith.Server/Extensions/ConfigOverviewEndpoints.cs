using System.Security.Claims;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Config.Overview;
using Microsoft.AspNetCore.Mvc;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-06-6e96a: the config overview's server half — the stored references and the runtime facts the catalog lacks.
/// The route needs config.read; each runtime section carries its own grant and is null without it.
/// </summary>
internal static class ConfigOverviewEndpoints
{
    internal static WebApplication MapConfigOverviewEndpoints(this WebApplication app)
    {
        app.MapGet("/api/config/overview",
                async (ClaimsPrincipal user, [FromServices] IConfigOverviewReader reader, CancellationToken ct) =>
                    Results.Ok(await reader.ReadAsync(user, ct)))
           .Needs(Permissions.ConfigRead);
        return app;
    }
}
