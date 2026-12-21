using System.Security.Claims;
using AgentSmith.Application.Services.Admin;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Connections;
using Microsoft.AspNetCore.Mvc;
using static AgentSmith.Server.Services.Config.ConfigStudioWriteGuard;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-20-7534b: giving connections to projects under connections.assign — the caller's assignable list
/// (installation-wide, global), and a project's list, read and replaced in the project (InProject) by its owner rule.
/// No answer names a secret.
/// </summary>
internal static class ConnectionEndpoints
{
    internal static WebApplication MapConnectionEndpoints(this WebApplication app)
    {
        app.MapGet("/api/connections", (ClaimsPrincipal user, ConnectionChoices choices) =>
            Results.Ok(new { connections = choices.List(user, []) })).Needs(Permissions.ConnectionsAssign);
        app.MapGet("/api/projects/{name}/connections", (string name, ClaimsPrincipal user, ProjectConnectionAssignment assignment) =>
            assignment.Read(user, name).Result())
            .Needs(Permissions.ConnectionsAssign).InProject(ProjectFrom.Route("name"));
        app.MapPut("/api/projects/{name}/connections", ReplaceAsync)
            .Needs(Permissions.ConnectionsAssign).InProject(ProjectFrom.Route("name"));
        return app;
    }

    internal static Task<IResult> ReplaceAsync(
        string name, ConnectionAssignRequest? request, ClaimsPrincipal user, HttpContext ctx,
        ProjectConnectionAssignment assignment, [FromServices] ConfigChangedSignal signal)
    {
        if (assignment.Find(name) is not { } project) return Task.FromResult(ConnectionAnswer.NotFound.Result());
        var connections = request?.Connections ?? [];
        if (assignment.Refusal(user, project, connections) is { } refused)
            return Task.FromResult(ConnectionAnswer.Refused(StatusCodes.Status403Forbidden, refused).Result());
        return GuardSignalingAsync(ctx, signal, () => assignment.Replace(user, project, connections, Attribution(ctx)).Result());
    }

    /// <summary>A PoC's connections, on the PoCs group: decided on the PoC (PocRouteAccess), then by its makers.</summary>
    internal static RouteGroupBuilder MapPocConnectionEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapGet("/pocs/{pocId:long}/connections", async (long pocId, ClaimsPrincipal user, PocConnectionAssignment assignment,
                CancellationToken ct) => (await assignment.ReadAsync(user, pocId, ct)).Result())
            .Needs(Permissions.ConnectionsAssign).InProject(ProjectFrom.Poc);
        pocs.MapPut("/pocs/{pocId:long}/connections", async (long pocId, ConnectionAssignRequest? request, ClaimsPrincipal user,
                PocConnectionAssignment assignment, CancellationToken ct) =>
                (await assignment.ReplaceAsync(user, pocId, request?.Connections ?? [], ct)).Result())
            .Needs(Permissions.ConnectionsAssign).InProject(ProjectFrom.Poc);
        return pocs;
    }
}
