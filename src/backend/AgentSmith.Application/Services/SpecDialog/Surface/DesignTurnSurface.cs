using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Dialogue;

namespace AgentSmith.Application.Services.SpecDialog.Surface;

/// <summary>
/// 2026-12-06-9801b: the surface a design turn was started on, as 9801a seeded it under
/// <see cref="ContextKeys.TurnSurface"/>. A pipeline that carries no surface is a person's, as every turn was before.
/// </summary>
public static class DesignTurnSurface
{
    public static TurnSurface Of(PipelineContext pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        return pipeline.TryGet<TurnSurface>(ContextKeys.TurnSurface, out var surface) ? surface : TurnSurface.Person;
    }
}
