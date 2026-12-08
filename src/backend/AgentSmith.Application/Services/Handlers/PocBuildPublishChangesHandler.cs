using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Commands;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3f: the turn's push (<see cref="PocBuildPublisher"/>) after the master ends. What went wrong in the turn's
/// pushes is added to the reply; the step never fails the turn.
/// </summary>
public sealed class PocBuildPublishChangesHandler(PocBuildPublisher publisher) : ICommandHandler<PocBuildPublishChangesContext>
{
    public async Task<CommandResult> ExecuteAsync(PocBuildPublishChangesContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Pipeline.TryGet<PocBuildTurn>(ContextKeys.PocBuildTurn, out var turn) || turn is null)
            return CommandResult.Ok("No poc-build turn was seeded; nothing to push.");
        var said = await publisher.PublishAsync(turn, cancellationToken);
        if (turn.Said.Count > 0)
        {
            var answer = context.Pipeline.TryGet<string>(ContextKeys.MasterAnswer, out var a) ? a : null;
            context.Pipeline.Set(ContextKeys.MasterAnswer, string.Join("\n\n", new[] { answer }.Concat(turn.Said.Distinct()).Where(s => !string.IsNullOrWhiteSpace(s))));
        }
        return CommandResult.Ok(said);
    }
}
