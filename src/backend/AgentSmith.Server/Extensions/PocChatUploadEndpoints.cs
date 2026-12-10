using System.Security.Claims;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Chat;
using AgentSmith.Server.Services.References;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-10-0bcec: screenshots and sample data into a PoC conversation, on pocs.write — a PoC maker holds no dialog.write,
/// so Work it out's upload, image and delete routes are not theirs. Each route finds the open PoC conversation on the dialog
/// id and asks <see cref="PocChatAdmission.MayReadAsync"/> (owner, co-makers, pocs.admin; its opener before it is shaped)
/// without taking the writer claim, then runs Work it out's own body: one ReferenceFile store, one cap, one deletion rule.
/// A dialog id that names no open PoC conversation, or one the caller may not reach, answers the empty 404, as the PoC
/// conversation's read and message routes do.
/// </summary>
internal static class PocChatUploadEndpoints
{
    internal static RouteGroupBuilder MapPocChatUploadEndpoints(this RouteGroupBuilder pocs)
    {
        pocs.MapPost("/pocs/chat/{dialogId}/images", UploadImageAsync).Needs(Permissions.PocsWrite);
        pocs.MapPost("/pocs/chat/{dialogId}/references", UploadSetAsync).Needs(Permissions.PocsWrite);
        pocs.MapGet("/pocs/chat/{dialogId}/images/{imageId:long}", ServeImageAsync).Needs(Permissions.PocsWrite);
        pocs.MapDelete("/pocs/chat/{dialogId}/references/{setId}", DeleteSetAsync).Needs(Permissions.PocsWrite);
        pocs.MapDelete("/pocs/chat/{dialogId}/images/{imageId:long}", DeleteImageAsync).Needs(Permissions.PocsWrite);
        return pocs;
    }

    internal static async Task<IResult> UploadImageAsync(
        string dialogId, HttpContext http, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        SpecDialogImageBody body, SpecDialogImageUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (await ReachedAsync(dialogId, http.User, sessions, admission, cancellationToken) is not { } session) return Results.NotFound();
        return await SpecDialogImageEndpoints.UploadAsync(http, dialogId, session.Project, body, upload, cancellationToken);
    }

    internal static async Task<IResult> UploadSetAsync(
        string dialogId, HttpContext http, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        ReferenceUploadBody body, ReferenceSetUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(http);
        if (await ReachedAsync(dialogId, http.User, sessions, admission, cancellationToken) is not { } session) return Results.NotFound();
        return await SpecDialogReferenceEndpoints.UploadAsync(http, dialogId, session.Project, body, upload, cancellationToken);
    }

    /// <summary>One image of this conversation; an image of any other answers like one that is not there.</summary>
    internal static async Task<IResult> ServeImageAsync(
        string dialogId, long imageId, ClaimsPrincipal user, SpecDialogSessionRepository sessions, PocChatAdmission admission,
        ReferenceFileRepository files, CancellationToken cancellationToken)
    {
        if (await ReachedAsync(dialogId, user, sessions, admission, cancellationToken) is not { } session) return Results.NotFound();
        var image = await files.GetAsync(imageId, cancellationToken);
        return image is null || image.SessionId != session.SessionId ? Results.NotFound() : Results.File(image.Content, image.MediaType);
    }

    internal static async Task<IResult> DeleteSetAsync(
        string dialogId, string setId, ClaimsPrincipal user, SpecDialogSessionRepository repository, PocChatAdmission admission,
        SpecDialogOwnership ownership, SpecDialogSessionManager sessions, SpecDialogTurnGate turnGate, ReferenceUploadDeletion deletion,
        CancellationToken cancellationToken) =>
        await ReachedAsync(dialogId, user, repository, admission, cancellationToken) is null ? Results.NotFound()
            : await SpecDialogUploadDeletionEndpoints.DeleteSetAsync(setId, dialogId, user, ownership, sessions, turnGate, deletion, cancellationToken);

    internal static async Task<IResult> DeleteImageAsync(
        string dialogId, long imageId, ClaimsPrincipal user, SpecDialogSessionRepository repository, PocChatAdmission admission,
        SpecDialogOwnership ownership, SpecDialogSessionManager sessions, SpecDialogTurnGate turnGate, ReferenceUploadDeletion deletion,
        CancellationToken cancellationToken) =>
        await ReachedAsync(dialogId, user, repository, admission, cancellationToken) is null ? Results.NotFound()
            : await SpecDialogUploadDeletionEndpoints.DeleteImageAsync(imageId, dialogId, user, ownership, sessions, turnGate, deletion, cancellationToken);

    /// <summary>The open PoC conversation on <paramref name="dialogId"/> when the caller may reach it; null otherwise.</summary>
    private static async Task<SpecDialogSession?> ReachedAsync(
        string dialogId, ClaimsPrincipal user, SpecDialogSessionRepository sessions, PocChatAdmission admission, CancellationToken ct)
    {
        var session = await sessions.GetOpenByThreadAsync(Services.DispatcherDefaults.PlatformDashboard, dialogId, ct);
        return session is not null && await admission.MayReadAsync(user, session, ct) ? session : null;
    }
}
