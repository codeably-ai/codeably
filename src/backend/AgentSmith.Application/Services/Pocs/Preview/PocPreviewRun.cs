using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>2026-12-07-77d3e: what every preview step starts from — the PoC row its run was seeded with, its target as the
/// configuration now holds it, and whether the run wakes (poc-preview-wake) or sleeps the preview; or why not.</summary>
public sealed class PocPreviewRun(IPocPreviewStore store, PocsConfigSource config)
{
    public async Task<(PocPreviewSubject? Poc, PocTargetConfig? Target, string? Refusal)> ResolveAsync(PocSeeds seeds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(seeds);
        if (seeds.PocId is not { } pocId || await store.ReadAsync(pocId, ct) is not { } poc)
            return (null, null, "A preview run needs the PoC it was seeded with; none was found.");
        if (config.Current().Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)) is not { } target)
            return (poc, null, $"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds.");
        return (poc, target, null);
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
