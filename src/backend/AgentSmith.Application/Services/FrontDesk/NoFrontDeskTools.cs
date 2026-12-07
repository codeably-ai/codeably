using AgentSmith.Contracts.Commands;
using Microsoft.Extensions.AI;

namespace AgentSmith.Application.Services.FrontDesk;

/// <summary>2026-12-06-d153d: the surface of a composition without the server's chat tools — the desk answers from the
/// message alone.</summary>
public sealed class NoFrontDeskTools : IFrontDeskToolSurface
{
    public IList<AITool> Tools(PipelineContext pipeline) => [];
}
