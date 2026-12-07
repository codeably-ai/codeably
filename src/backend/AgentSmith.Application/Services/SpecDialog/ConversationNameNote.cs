using AgentSmith.Application.Services.SpecDialog.Surface;
using AgentSmith.Contracts.Commands;

namespace AgentSmith.Application.Services.SpecDialog;

/// <summary>
/// 2026-11-04-96a0a: the line under the reply contract that asks for the conversation's name. Rendered only on a turn
/// seeded as nameable, which is the turn name_conversation is offered on, so it never asks for a tool the turn lacks.
/// 2026-12-07-023da: its text follows the turn's surface (<see cref="ReplySurfaceLines.NameNote"/>).
/// </summary>
public static class ConversationNameNote
{
    public static string Render(PipelineContext pipeline) =>
        pipeline.TryGet<bool>(ContextKeys.SpecDialogNameable, out var nameable) && nameable
            ? ReplySurfaceLines.NameNote(DesignTurnSurface.Of(pipeline))
            : string.Empty;
}
