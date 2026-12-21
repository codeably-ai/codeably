using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Investigation;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.Investigation;

/// <summary>2026-12-20-7534h: the investigate run's closing step — the master's finding becomes the run's result, which the
/// conversation reads back when the run ends. An answer that holds no finding fails the run, naming what was missing.</summary>
public sealed class CollectInvestigationFindingHandler : ICommandHandler<CollectInvestigationFindingContext>
{
    public const string NoFinding =
        "The investigation master answered no finding: one JSON object with cause, confidence, evidence and files.";

    public Task<CommandResult> ExecuteAsync(CollectInvestigationFindingContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pipeline = context.Pipeline;
        var answer = pipeline.TryGet<string>(ContextKeys.MasterAnswer, out var a) ? a : null;
        if (InvestigationFindingReader.Read(answer) is not { } finding) return Task.FromResult(CommandResult.Fail(NoFinding));
        pipeline.Set(ContextKeys.InvestigationFinding, finding);
        var runId = pipeline.TryGet<string>(ContextKeys.RunId, out var id) && !string.IsNullOrEmpty(id) ? id : "run";
        return Task.FromResult(CommandResult.Ok(finding.Render(runId)));
    }
}
