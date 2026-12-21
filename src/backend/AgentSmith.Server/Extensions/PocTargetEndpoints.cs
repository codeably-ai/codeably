using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Targets;

namespace AgentSmith.Server.Extensions;

/// <summary>2026-11-23-933dd: the Install action of a PoC target, on the PoCs group (pocs.enabled off answers 404). It
/// needs pocs.admin, global: it writes into the target's source repo through a run on the installation. 2026-12-21-0b32:
/// ?adopt=true is Adopt chart — the same run taking codeably's guarded chart and app/poc.yaml over the operator's.</summary>
internal static class PocTargetEndpoints
{
    internal static RouteGroupBuilder MapPocTargetEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapPost("/pocs/targets/{name}/install", InstallAsync).Needs(Permissions.PocsAdmin);
        return pocs;
    }

    internal static async Task<IResult> InstallAsync(string name, bool? adopt, PocTargetInstallLauncher launcher, CancellationToken cancellationToken) =>
        await launcher.InstallAsync(name, adopt == true, cancellationToken) is { } answer ? Results.Ok(answer) : Results.NotFound();
}
