using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.Preview;
using AgentSmith.Server.Services.Pocs.Variables;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-23-933dg: a PoC's variables, on the PoCs group. GET answers names, kinds, setters and times — and plain values
/// only, which are committed in plain text; PUT starts a poc-variables run for a caller who may act on the PoC (another
/// person's PoC answers the empty 404) and answers its line. No answer echoes a secret value. 2026-11-23-c81ed: on a
/// deployed PoC a poc-apply run follows at once (<see cref="PocVariableApply"/>); otherwise the change applies at the next deploy.
/// 2026-12-14-666cd: a write renders an up preview again (<see cref="PocPreviewWakeLauncher.RefreshAsync"/>: its variables
/// stamp is stale now), so the preview restarts with the change; an asleep one takes it at its next wake.
/// </summary>
internal static class PocVariableEndpoints
{
    internal static RouteGroupBuilder MapPocVariableEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/{pocId:long}/variables", ReadAsync)
            .Needs(Permissions.PocsRead).InProject(ProjectFrom.Poc);
        pocs.MapPut("/pocs/{pocId:long}/variables", WriteAsync)
            .Needs(Permissions.PocsWrite).InProject(ProjectFrom.Poc);
        return pocs;
    }

    internal static async Task<IResult> ReadAsync(long pocId, PocVariableReader reader, CancellationToken cancellationToken) =>
        await reader.ReadAsync(pocId, cancellationToken) is { } view ? Results.Ok(view) : Results.NotFound();

    internal static async Task<IResult> WriteAsync(
        long pocId, PocVariablesRequest? request, ClaimsPrincipal user, PocRepository pocs, PocActAccess access,
        PocVariableLauncher launcher, PocVariableApply apply, PocPreviewWakeLauncher previews, ILoggerFactory logs,
        CancellationToken cancellationToken)
    {
        if (await pocs.FindAsync(pocId, cancellationToken) is not { } poc || !access.MayAct(user, poc)) return Results.NotFound();
        var entries = PocVariableEntries.Of(request?.Set, request?.Delete);
        if (entries.Count == 0) return PocRefusal.BadRequest("A variables write names at least one variable to set or delete.").Answer();
        var person = SpecDialogOwnership.PrincipalOf(user);
        var (answer, refusal) = await launcher.RunAsync(poc, entries, person, cancellationToken);
        if (answer is null) return refusal!.Answer();
        await RefreshAsync(previews, poc, person, logs, cancellationToken);
        return Results.Ok(await apply.AfterAsync(poc.Id, answer, person, cancellationToken));
    }

    // 2026-12-14-666cd: the variables are written either way; a preview that could not be queued is said in the log, and
    // the sleeper renders a stale up preview again on its next pass.
    private static async Task RefreshAsync(
        PocPreviewWakeLauncher previews, Poc poc, string person, ILoggerFactory logs, CancellationToken cancellationToken)
    {
        try
        {
            await previews.RefreshAsync(poc, person, null, cancellationToken);
        }
        catch (Exception thrown) when (thrown is not OperationCanceledException)
        {
            logs.CreateLogger(typeof(PocVariableEndpoints)).LogWarning(thrown,
                "The preview of PoC {PocId} could not be queued to render its changed variables", poc.Id);
        }
    }
}
