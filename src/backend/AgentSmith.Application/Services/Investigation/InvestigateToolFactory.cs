using AgentSmith.Application.Services.Connections;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.Investigation;

/// <summary>2026-12-20-7534h: the investigate tool of one design turn, over the turn its server seeded. Without the server's
/// launcher (the CLI) the tool says it cannot start one.</summary>
public sealed class InvestigateToolFactory(ConnectionSelection selection, IInvestigationLauncher? launcher = null)
{
    public AIFunction Tool(PipelineContext pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        var turn = pipeline.TryGet<InvestigationTurn>(ContextKeys.SpecDialogInvestigationTurn, out var t) ? t : null;
        return new InvestigateToolHost(launcher, selection, turn).Tool();
    }
}
