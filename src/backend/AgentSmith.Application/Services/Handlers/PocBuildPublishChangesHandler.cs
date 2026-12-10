using AgentSmith.Application.Models;
using AgentSmith.Application.Services.Pocs.Chat;
using AgentSmith.Contracts.Commands;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Handlers;

/// <summary>
/// 2026-12-07-77d3f: the turn's push (<see cref="PocBuildPublisher"/>) after the master ends. What went wrong in the turn's
/// pushes is added to the reply; the step never fails the turn. 2026-12-10-0bceb: a red check sends the master back once,
/// with the check's output in its prompt (ContextKeys.PocBuildCheckRed) and this step after it again; the first pass's
/// answer is the reply. Still red after that pass, nothing is pushed and the reply says so in one plain sentence — never
/// the compiler's output.
/// </summary>
public sealed class PocBuildPublishChangesHandler(PocBuildPublisher publisher) : ICommandHandler<PocBuildPublishChangesContext>
{
    public const string NotShown = "This change is not in the preview yet: it did not build, so the preview keeps its last state. "
        + "Ask for it again, or describe it another way.";

    public async Task<CommandResult> ExecuteAsync(PocBuildPublishChangesContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!context.Pipeline.TryGet<PocBuildTurn>(ContextKeys.PocBuildTurn, out var turn) || turn is null)
            return CommandResult.Ok("No poc-build turn was seeded; nothing to push.");
        var said = await publisher.PublishAsync(turn, cancellationToken);
        var pipeline = context.Pipeline;
        var repaired = pipeline.Has(ContextKeys.PocBuildCheckRed);
        if (turn.CheckRed is { } red && !repaired)
        {
            pipeline.Set(ContextKeys.PocBuildCheckRed, red);
            pipeline.Set(ContextKeys.PocBuildFirstAnswer, pipeline.TryGet<string>(ContextKeys.MasterAnswer, out var first) ? first ?? string.Empty : string.Empty);
            return CommandResult.OkAndContinueWith("The check is red; it goes back to the master once with its output",
                new PipelineCommand(CommandNames.AgenticMaster), new PipelineCommand(CommandNames.PocBuildPublishChanges));
        }
        if (repaired && pipeline.TryGet<string>(ContextKeys.PocBuildFirstAnswer, out var kept))
            pipeline.Set(ContextKeys.MasterAnswer, kept ?? string.Empty);
        if (turn.CheckRed is not null) turn.Say(NotShown);
        if (turn.Said.Count > 0)
        {
            var answer = pipeline.TryGet<string>(ContextKeys.MasterAnswer, out var a) ? a : null;
            pipeline.Set(ContextKeys.MasterAnswer, string.Join("\n\n", new[] { answer }.Concat(turn.Said.Distinct()).Where(s => !string.IsNullOrWhiteSpace(s))));
        }
        return CommandResult.Ok(said);
    }
}
