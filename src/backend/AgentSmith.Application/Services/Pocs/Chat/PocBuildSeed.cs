using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Contracts.Sandbox;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: a freshly shaped PoC's first version — the template app (DESIGN.md the installation's when the look
/// is installation, the template's neutral one when plain) written to the PoC's branch through PocFolderWrite, loaded into
/// the build sandbox as its snapshot, and the preview woken.
/// </summary>
public sealed class PocBuildSeed(
    PocTemplateAppFiles template, PocsConfigSource config, PocBuildBranchWrite branch, PocBuildCheckout checkout,
    IPocPreviewStore previews, IPocPreviewWakes wakes)
{
    public async Task<string> SeedAsync(PocBuildTurn turn, long pocId, string look, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(turn);
        if (await previews.ReadAsync(pocId, ct) is not { } poc) return "The PoC was shaped but cannot be read back.";
        var theme = string.Equals(look, PocShapeChoices.InstallationLook, StringComparison.OrdinalIgnoreCase) ? config.All().Theme : null;
        IReadOnlyList<ReferenceSetFile> files = [.. template.Files(theme).Select(f => new ReferenceSetFile(f.Path, f.Bytes))];
        try
        {
            var sha = await branch.WriteAsync(turn, poc, files, "seeded from the template", ct);
            await checkout.LoadAsync(turn, files, ct);
            return $"'{poc.Name}' is seeded from template {template.Version()} as commit {sha} on {poc.Branch}. {await wakes.WakeAsync(pocId, turn.Actor, ct)}";
        }
        catch (InvalidOperationException ex)
        {
            return $"'{poc.Name}' exists, but its branch could not be seeded: {ex.Message}.";
        }
    }
}
