using AgentSmith.Application.Services.Tools;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;
using AgentSmith.Contracts.Pocs;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Pocs.Chat;

/// <summary>
/// 2026-12-07-77d3f: the tools a poc-builder-master turn works with, over the turn the runner seeded — the PoC's files and
/// shell (<see cref="PocBuildToolHost"/>), shape_poc, show_changes, and ask_human with its question batch. 2026-12-14-666cd:
/// and request_variable (<see cref="RequestVariableToolHost"/>), on the conversation's own dialogue. 2026-12-14-666cc: and
/// write_mock/read_mock (<see cref="RenderReferenceToolFactory.Sketches"/>), unmerged — the PoC's write_file addresses
/// files under /work/poc alone. 2026-12-20-7534c: and data_read over the PoC's database connections (<see cref="DataReadToolHost"/>),
/// none given, no tool.
/// </summary>
public sealed class PocBuildSurface(
    IPocShaper shaper, PocBuildSeed seed, PocBuildPublisher publisher, Variables.PocVariableRules rules,
    RenderReferenceToolFactory sketches, IDialogueTransport? transport = null, DataReadToolHostFactory? dataRead = null)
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
            .. new RequestVariableToolHost(turn, rules, transport, JobId(pipeline)).GetTools(null, null),
            .. sketches.Sketches(pipeline),
            .. dataRead?.Create(pipeline, turn.Connections, turn.PocId)?.GetTools(null, null) ?? [], // 2026-12-20-7534c
        ];
    }

    private static string? JobId(PipelineContext pipeline) =>
        pipeline.TryGet<string>(ContextKeys.DialogueJobId, out var id) && !string.IsNullOrEmpty(id) ? id : null;
}
