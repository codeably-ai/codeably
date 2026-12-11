using System.Security.Claims;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-11-470db: Take over — the page moves a Work it out conversation's writer claim from the agent that leads it
/// over MCP to itself; from then on talk is told it was taken over. Who may watch the conversation may take it over.
/// </summary>
internal static class SpecDialogTakeOverEndpoints
{
    internal static WebApplication MapSpecDialogTakeOverEndpoints(this WebApplication app)
    {
        app.MapPost("/api/spec-dialog/{dialogId}/take-over", (Delegate)TakeOverAsync)
           .Needs(Security.Permissions.DialogWrite).InProject(Security.ProjectFrom.Dialog);
        return app;
    }

    internal static async Task<IResult> TakeOverAsync(
        string dialogId, ClaimsPrincipal user, SpecDialogOwnership ownership, DialogWriterAdmission writers,
        CancellationToken cancellationToken)
    {
        if (!await ownership.MayWatchAsync(dialogId, user, cancellationToken))
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        return await writers.TakeOverAsync(dialogId, cancellationToken) ? Results.NoContent() : Results.NotFound();
    }
}
