using System.Security.Claims;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.Templates;
using AgentSmith.Server.Services.Theme;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-11-23-933da: the PoCs area. Every PoC route is mapped on one group behind <see cref="PocsGate"/>, so with
/// pocs.enabled off each answers an empty 404 to a caller holding its permissions. The group's prefix is /api and each
/// route names /pocs itself, so the list's pattern is /api/pocs without the trailing slash an empty route would add. The list needs pocs.read, which is
/// global-only, so it declares no project; its rows are the PoCs the caller owns or co-makes (2026-12-01-9351b), every PoC for a global reader. PoC-keyed routes
/// of later slices are /api/pocs/{pocId:long}/… with InProject(ProjectFrom.Poc).
/// 2026-11-23-933db: an upload (one ZIP, bounded at pocs.archive.max_zip_mb) and its Start need pocs.write, global and
/// with no project source: the upload belongs to the caller, read back with their own key.
/// 2026-12-07-77d3a: the template app downloads as a ZIP for every pocs.read holder, its DESIGN.md the installation's
/// theme.design_md when one is set; a theme store that cannot be read answers 503 rather than the wrong look.
/// 2026-12-09-06d8: the installation's uploaded template downloads the same way; codeably's answers 404 once an upload exists
/// and pocs.template.offer_codeably is off.
/// </summary>
internal static class PocEndpoints
{
    internal static WebApplication MapPocEndpoints(this WebApplication app)
    {
        app.MapPocInstallationTemplateEndpoints(); // 2026-12-09-06d8: the settings side, outside the switch
        var pocs = app.MapGroup("/api").AddEndpointFilter<PocsGate>();
        pocs.MapGet("/pocs", ListAsync).Needs(Permissions.PocsRead);
        pocs.MapPost("/pocs/uploads", UploadAsync).Needs(Permissions.PocsWrite);
        pocs.MapGet("/pocs/template-app", TemplateAppAsync).Needs(Permissions.PocsRead); // 2026-12-07-77d3a
        pocs.MapGet("/pocs/installation-template", InstallationTemplateAsync).Needs(Permissions.PocsRead); // 2026-12-09-06d8
        pocs.MapPost("/pocs/uploads/{uploadId}/import", ImportAsync).Needs(Permissions.PocsWrite);
        pocs.MapPocRevisionEndpoints(); // 2026-11-23-933dc
        pocs.MapPocTargetEndpoints(); // 2026-11-23-933dd
        pocs.MapPocVariableEndpoints(); // 2026-11-23-933dg
        pocs.MapPocActEndpoints(); // 2026-11-23-c81ed
        pocs.MapPocLifetimeEndpoints(); // 2026-11-23-c81ee
        pocs.MapPocPreviewEndpoints(); // 2026-12-07-77d3e
        pocs.MapPocChatEndpoints(); // 2026-12-07-77d3f
        pocs.MapPocChatUploadEndpoints(); // 2026-12-10-0bcec
        pocs.MapPocChatSketchEndpoints(); // 2026-12-14-666cc
        pocs.MapPocSketchShareEndpoints(); // 2026-12-14-666cb
        pocs.MapPocImageEndpoints(); // 2026-12-01-b518c
        pocs.MapPocNamingEndpoints(); // 2026-12-01-b518d
        pocs.MapPocTransferEndpoints(); // 2026-12-01-bfd2a
        pocs.MapPocMakerEndpoints().MapPocRunStepEndpoints(); // 2026-12-01-9351b
        pocs.MapPocSignInEndpoints().MapPocAudienceEndpoints(); // 2026-12-20-7534a, 2026-12-20-7534e
        pocs.MapPocConnectionEndpoints(); // 2026-12-20-7534b
        pocs.MapDataEndpoints(); // 2026-12-20-7534c
        pocs.MapPocConsentPromptEndpoint(); // 2026-12-20-7534d
        pocs.MapTicketPreviewEndpoints(); // 2026-12-20-7534j: a ticket branch's preview, on runs.read in its project
        return app;
    }

    // Internal so the endpoint tests drive the real reader without a host.
    internal static async Task<IResult> ListAsync(ClaimsPrincipal user, PocListReader reader, CancellationToken cancellationToken) =>
        Results.Ok(await reader.ReadAsync(user, cancellationToken));

    internal static async Task<IResult> TemplateAppAsync(
        InstallationThemeReader theme, PocTemplateAppFiles template, PocTemplateAppZip zip, PocInstallationTemplates offers,
        CancellationToken cancellationToken)
    {
        if (!await offers.OffersCodeablyAsync(cancellationToken)) return Results.NotFound(); // 2026-12-09-06d8
        if (!theme.TryRead(out var installation)) return ThemeUnreadable();
        return Results.File(zip.Zip(template.Files(installation)), "application/zip", zip.FileName(template.Version()));
    }

    // 2026-12-09-06d8: the newest upload, read through the intake again (pocs.archive may have tightened since), DESIGN.md
    // the installation's when a theme is set, under the same top folder as codeably's template.
    internal static async Task<IResult> InstallationTemplateAsync(
        InstallationThemeReader theme, PocInstallationTemplates offers, PocInstallationTemplateFiles template, PocTemplateAppZip zip,
        TicketProjects projects, CancellationToken cancellationToken)
    {
        if (await offers.NewestArchiveAsync(cancellationToken) is not { } newest) return Results.NotFound();
        if (!theme.TryRead(out var installation)) return ThemeUnreadable();
        var (files, refusal) = template.Read(newest.Zip, projects.Config().Pocs.Archive, installation);
        if (files is null)
            return Results.Text($"The installation's PoC template no longer passes the import checks: {refusal}. Upload it again "
                + "in the PoCs settings.", "text/plain", statusCode: StatusCodes.Status409Conflict);
        return Results.File(zip.Zip(files), "application/zip", newest.FileName);
    }

    private static IResult ThemeUnreadable() =>
        Results.Problem("The installation theme could not be read, so the template's DESIGN.md is unknown.",
            statusCode: StatusCodes.Status503ServiceUnavailable);

    internal static async Task<IResult> UploadAsync(
        HttpContext context, PocUploadBody body, PocUploadAdmission admission, TicketProjects projects, CancellationToken cancellationToken)
    {
        var maxZipMb = projects.Config().Pocs.Archive.MaxZipMb;
        if (await body.ReadAsync(context, maxZipMb, cancellationToken) is not { } upload)
            return Results.Text($"The upload is larger than pocs.archive.max_zip_mb ({maxZipMb} MB), the bound that keeps an upload "
                + "from filling the server's memory.", "text/plain", statusCode: StatusCodes.Status413PayloadTooLarge);
        var (answer, refusal) = await admission.AdmitAsync(context.User, upload, cancellationToken);
        return answer is not null ? Results.Ok(answer) : refusal!.Answer();
    }

    internal static async Task<IResult> ImportAsync(
        string uploadId, PocImportRequest? request, ClaimsPrincipal user, PocImportLauncher launcher, CancellationToken cancellationToken)
    {
        if (request is null) return PocImportRefusals.BadChoice.Answer();
        var (answer, refusal) = await launcher.ImportAsync(user, uploadId, request, cancellationToken);
        return answer is not null ? Results.Json(answer, statusCode: StatusCodes.Status201Created) : refusal!.Answer();
    }
}
