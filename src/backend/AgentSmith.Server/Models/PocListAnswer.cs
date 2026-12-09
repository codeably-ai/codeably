namespace AgentSmith.Server.Models;

/// <summary>2026-11-23-933da: GET /api/pocs — the PoCs the caller sees, whether the Import button is theirs, and the
/// targets for the target strip (a repo ref holds no secret, so every pocs.read holder sees them). 2026-12-07-77d3a: the
/// version of the template app the download serves. 2026-12-09-06d8: null when codeably's template is not offered (an
/// upload exists and pocs.template.offer_codeably is off); the installation's uploaded template, when there is one.</summary>
public sealed record PocListAnswer(IReadOnlyList<PocListItem> Pocs, bool MayImport, IReadOnlyList<PocTargetView> Targets)
{
    public string? TemplateVersion { get; init; }

    public Services.Pocs.Templates.PocTemplateVersionView? InstallationTemplate { get; init; }
}
