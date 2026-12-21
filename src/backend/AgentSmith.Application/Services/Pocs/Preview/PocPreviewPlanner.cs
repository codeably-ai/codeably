using System.Text;
using AgentSmith.Application.Services.Pocs.Branch;
using AgentSmith.Application.Services.Pocs.TemplateApp;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: plans a preview run. A wake reads the PoC's folder at its branch head for its TEMPLATE_VERSION (a
/// folder without one was not built from the template, and has no live preview) and plans one replica of that version's
/// dev image; a sleep plans zero replicas of the version the preview last ran. Both resolve the preview's place first.
/// </summary>
public sealed class PocPreviewPlanner(
    PocPreviewPlace place, IPocBranchFiles branches, PocPreviewImage image, PocPreviewFrame frame)
{
    public async Task<(PocPreviewPlan? Plan, string? Refusal)> WakeAsync(
        PocPreviewSubject poc, PocTargetConfig target, PocArchiveLimits limits, string? origin, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var read = await branches.HeadAsync(new PocBranchRevision(target.Name, poc.Branch, poc.Folder, null, null, poc.SourceRepo), limits, ct);
        if (read.Failure is { } failed) return (null, failed);
        if (read.Refusal is { } refused) return (null, $"the PoC's folder cannot be read for a preview: {refused.Reason}");
        if (VersionOf(read) is not { } version)
            return (null, $"'{poc.Name}' was not built from the template app (its folder holds no {PocTemplateAppFiles.VersionFile}); "
                + "a live preview is the template's");
        var (plan, unplanned) = await PlanAsync(poc, target, version, 1, read.CommitSha, frame.AncestorsFor(origin), ct);
        return (plan is null ? null : plan with { Files = read.Files }, unplanned); // 2026-12-10-0bcea: the sync pushes these
    }

    public Task<(PocPreviewPlan? Plan, string? Refusal)> SleepAsync(
        PocPreviewSubject poc, PocTargetConfig target, string version, CancellationToken ct) =>
        PlanAsync(poc, target, version, 0, null, frame.AncestorsFor(null), ct);

    private async Task<(PocPreviewPlan?, string?)> PlanAsync(
        PocPreviewSubject poc, PocTargetConfig target, string version, int replicas, string? head, string ancestors, CancellationToken ct)
    {
        var (ns, host, misplaced) = await place.ResolveAsync(poc, target, ct);
        if (misplaced is not null) return (null, misplaced);
        var (registry, repository, digest, noImage) = image.Of(version);
        if (noImage is not null) return (null, noImage);
        return (new PocPreviewPlan(ns!, host!, registry!, repository!, digest!, replicas, version, head, ancestors), null);
    }

    private static string? VersionOf(PocBranchRead read) =>
        read.Files.FirstOrDefault(f => f.Path == PocTemplateAppFiles.VersionFile) is { } file
            && Encoding.UTF8.GetString(file.Content).Trim() is { Length: > 0 } version ? version : null;
}
