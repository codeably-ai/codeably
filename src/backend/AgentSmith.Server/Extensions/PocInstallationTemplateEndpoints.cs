using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.Templates;
using AgentSmith.Server.Services.Tickets;
using Microsoft.AspNetCore.Mvc;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// 2026-12-09-06d8: the installation's own PoC template in the settings — upload a version and delete one (config.write),
/// list them (config.read). Outside the PoCs switch like the other PoC settings checks, so a template can be set up before
/// anyone sees the PoCs page. An upload is bounded by pocs.archive.max_zip_mb before its body is read, as a PoC upload is.
/// Services are named [FromServices]: a host that composes no PoC services must not read them as a body.
/// </summary>
internal static class PocInstallationTemplateEndpoints
{
    internal const string Route = "/api/config/pocs/installation-template";

    internal static WebApplication MapPocInstallationTemplateEndpoints(this WebApplication app)
    {
        app.MapGet(Route, VersionsAsync).Needs(Permissions.ConfigRead);
        app.MapPost(Route, UploadAsync).Needs(Permissions.ConfigWrite);
        app.MapDelete(Route + "/{id}", DeleteAsync).Needs(Permissions.ConfigWrite);
        return app;
    }

    internal static async Task<IResult> VersionsAsync([FromServices] PocInstallationTemplates templates, CancellationToken cancellationToken) =>
        Results.Ok(await templates.VersionsAsync(cancellationToken));

    internal static async Task<IResult> UploadAsync(
        HttpContext context, [FromServices] PocUploadBody body, [FromServices] PocInstallationTemplates templates, [FromServices] TicketProjects projects,
        CancellationToken cancellationToken)
    {
        var maxZipMb = projects.Config().Pocs.Archive.MaxZipMb;
        if (await body.ReadAsync(context, maxZipMb, cancellationToken) is not { } upload)
            return Results.Text($"The template is larger than pocs.archive.max_zip_mb ({maxZipMb} MB), the bound that keeps an upload "
                + "from filling the server's memory.", "text/plain", statusCode: StatusCodes.Status413PayloadTooLarge);
        var (version, refusal) = await templates.AddAsync(upload.FileName, upload.Archive, cancellationToken);
        return version is not null ? Results.Json(version, statusCode: StatusCodes.Status201Created) : refusal!.Answer();
    }

    internal static async Task<IResult> DeleteAsync(string id, [FromServices] PocInstallationTemplates templates, CancellationToken cancellationToken) =>
        await templates.DeleteAsync(id, cancellationToken) ? Results.NoContent() : Results.NotFound();
}
