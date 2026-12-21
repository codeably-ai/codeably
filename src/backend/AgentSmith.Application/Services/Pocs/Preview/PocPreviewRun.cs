using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: what every preview step starts from — the PoC row its run was seeded with, its target as the
/// configuration now holds it, and whether the run wakes (poc-preview-wake) or sleeps the preview; or why not.
/// 2026-12-20-7534j: a PreviewId seed names a ticket branch preview's row, a PocId seed its PoC's row as before; a branch
/// preview's repository is resolved from its project as the configuration now holds it.</summary>
public sealed class PocPreviewRun(IPocPreviewStore store, PocsConfigSource config)
{
    public async Task<(PocPreviewSubject? Poc, PocTargetConfig? Target, string? Refusal)> ResolveAsync(PocSeeds seeds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        var subject = seeds.PreviewId is { } previewId ? await store.ReadAsync(new PreviewId(previewId), ct)
            : seeds.PocId is { } pocId ? await store.ReadAsync(pocId, ct) : null;
        if (subject is not { } poc) return (null, null, "A preview run needs the PoC or the ticket preview it was seeded with; none was found.");
        if (config.Current().Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return (poc, null, $"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds.");
        if (!poc.IsBranch) return (poc, target, null);
        var repo = config.All().Projects.TryGetValue(poc.Project ?? string.Empty, out var project)
            ? project.Repos.FirstOrDefault(r => string.Equals(r.Name, poc.Repo, StringComparison.OrdinalIgnoreCase)) : null;
        return repo is null
            ? (poc, null, $"The preview '{poc.Name}' reads repository '{poc.Repo}' of project '{poc.Project}', which the configuration no longer holds.")
            : (poc with { SourceRepo = repo }, target, null);
    }

    public static bool Wakes(PipelineContext pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        return !(pipeline.TryGet<string>(ContextKeys.PipelineName, out var name)
            && string.Equals(name, PipelinePresets.PocPreviewSleepName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>2026-12-07-77d3f: a poc-draft-remove run, which removes the preview instead of rendering it.</summary>
    public static bool Removes(PipelineContext pipeline) =>
        pipeline.TryGet<string>(ContextKeys.PipelineName, out var name)
        && string.Equals(name, PipelinePresets.PocDraftRemoveName, StringComparison.OrdinalIgnoreCase);

    public static bool Settled(PipelineContext pipeline) =>
        pipeline.TryGet<string>(ContextKeys.PocPreviewSettled, out var settled) && !string.IsNullOrEmpty(settled);
}
