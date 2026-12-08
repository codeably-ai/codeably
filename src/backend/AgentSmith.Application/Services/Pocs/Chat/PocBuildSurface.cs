using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: the tools a poc-builder-master turn works with, over the turn the runner seeded — the PoC's files and
/// shell (<see cref="PocBuildToolHost"/>), shape_poc, show_changes, and ask_human with its question batch.
/// </summary>
public sealed class PocBuildSurface(IPocShaper shaper, PocBuildSeed seed, PocBuildPublisher publisher)
{
    public IList<AITool> Tools(PipelineContext pipeline, IToolHost human, int? runCommandTimeoutSeconds)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        ArgumentNullException.ThrowIfNull(human);
        if (!pipeline.TryGet<PocBuildTurn>(ContextKeys.PocBuildTurn, out var turn) || turn is null)
            throw new InvalidOperationException("A poc-build turn runs without the turn its runner seeds.");
        return
        [
            .. new PocBuildToolHost(turn, runCommandTimeoutSeconds).GetTools(null, null),
            .. new ShapePocToolHost(turn, shaper, seed).GetTools(null, null),
            .. new ShowChangesToolHost(turn, publisher).GetTools(null, null),
            .. human.GetTools(null, null),
        ];
    }
}
