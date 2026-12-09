using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Application.Services.Pocs.TemplateApp;

/// <summary>
/// 2026-12-09-06d8: the installation's own PoC template, an uploaded ZIP, read through the PoC intake — every rule a PoC
/// import is held to, the root Dockerfile among them — so a template people download passes the import it is meant for.
/// Its files come back top folder stripped, DESIGN.md the installation's theme.design_md when a theme is set.
/// </summary>
public sealed class PocInstallationTemplateFiles(PocArchiveReader reader)
{
    /// <summary>The template's files, or the sentence why <paramref name="zip"/> is refused under <paramref name="limits"/>.</summary>
    public (IReadOnlyList<PocTemplateAppFile>? Files, string? Refusal) Read(byte[] zip, PocArchiveLimits limits, ThemeConfig? theme)
    {
        var intake = reader.Intake(zip, limits);
        if (intake.Refusal is { } refusal) return (null, refusal);
        return (PocTemplateAppFiles.WithDesign([.. intake.Files.Select(f => new PocTemplateAppFile(f.Path, f.Bytes))], theme), null);
    }
}
