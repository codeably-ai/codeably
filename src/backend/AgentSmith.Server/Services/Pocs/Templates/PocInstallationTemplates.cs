using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Templates;

/// <summary>
/// 2026-12-09-06d8: the installation's own PoC template — uploaded ZIPs in the ReferenceFile byte store under one session
/// key, as a person's PoC uploads are under theirs; no conversation deletion reaches it. Every upload is a new version and
/// the newest is the one offered. An upload is admitted only when the PoC intake admits it under pocs.archive, so a
/// template without a root Dockerfile is refused with the intake's sentence.
/// </summary>
internal sealed class PocInstallationTemplates(ReferenceSetRepository files, PocInstallationTemplateFiles template, TicketProjects projects)
{
    public const string Session = "poc-template:installation";

    private const string ZipMediaType = "application/zip";
    private const string FallbackName = "template.zip";
    private const int MaxNameChars = 200; // not a limit: keeps the stored name inside the ReferenceFile path column

    /// <summary>Every version, newest first.</summary>
    public async Task<IReadOnlyList<PocTemplateVersionView>> VersionsAsync(CancellationToken ct) =>
        [.. (await files.ListAsync(Session, ct)).Reverse().Select(s => new PocTemplateVersionView(s.SetId, s.Name, s.Bytes, s.At))];

    /// <summary>The version offered, or null when nothing is uploaded.</summary>
    public async Task<PocTemplateVersionView?> NewestAsync(CancellationToken ct) => (await VersionsAsync(ct)).FirstOrDefault();

    /// <summary>Whether codeably's template is offered: always without an upload, else as pocs.template.offer_codeably says.</summary>
    public async Task<bool> OffersCodeablyAsync(CancellationToken ct) => OffersCodeably(projects.Config().Pocs, await NewestAsync(ct));

    /// <summary>Whether codeably's template is offered beside <paramref name="uploaded"/> under <paramref name="pocs"/>.</summary>
    public static bool OffersCodeably(PocsConfig pocs, PocTemplateVersionView? uploaded) =>
        uploaded is null || pocs.Template.OfferCodeably;

    /// <summary>Stores <paramref name="zip"/> as the newest version, or the refusal that names why it is not a template.</summary>
    public async Task<(PocTemplateVersionView? Version, PocRefusal? Refusal)> AddAsync(string fileName, byte[] zip, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(zip);
        if (zip.Length == 0) return (null, PocRefusal.BadRequest("Send one ZIP file in the form field 'file'."));
        var (_, refusal) = template.Read(zip, projects.Config().Pocs.Archive, theme: null);
        if (refusal is not null)
            return (null, new PocRefusal(StatusCodes.Status422UnprocessableEntity, $"This ZIP can't be a PoC template: {refusal}."));
        var stored = await files.AddAsync(Session,
            [new ReferenceFile { RelativePath = StoredName(fileName), MediaType = ZipMediaType, Content = zip }], ct);
        return (new PocTemplateVersionView(stored.SetId, stored.Name, stored.Bytes, stored.At), null);
    }

    /// <summary>Removes one version; false when there is no version of that id.</summary>
    public async Task<bool> DeleteAsync(string id, CancellationToken ct)
    {
        var versions = await VersionsAsync(ct);
        if (versions.All(v => v.Id != id)) return false;
        await files.DeleteSetsExceptAsync(Session, [.. versions.Where(v => v.Id != id).Select(v => v.Id)], ct);
        return true;
    }

    /// <summary>The newest version's file name and bytes, or null when nothing is uploaded.</summary>
    public async Task<(string FileName, byte[] Zip)?> NewestArchiveAsync(CancellationToken ct) =>
        await NewestAsync(ct) is { } newest && (await files.FilesAsync(Session, newest.Id, ct)) is [var file, ..]
            ? (file.Path, file.Content)
            : null;

    private static string StoredName(string fileName)
    {
        var name = Path.GetFileName(fileName.Replace('\\', '/'));
        return name.Length is 0 or > MaxNameChars ? FallbackName : name;
    }
}
