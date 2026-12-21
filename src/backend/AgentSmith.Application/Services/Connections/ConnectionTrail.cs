using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Events;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Connections;

/// <summary>2026-12-20-7534g: a connection left out of a run — unreachable, delegated, unapproved — shows as a line on the
/// running step (an L1StepDetail event); the run goes on. A line that cannot be shown is logged only.</summary>
public sealed class ConnectionTrail(IEventPublisher events, IRunContextAccessor runContext, ILogger<ConnectionTrail> logger)
{
    public const string Origin = "connections";

    public async Task ShowAsync(PipelineContext pipeline, string line, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        logger.LogInformation("Connections: {Line}", line);
        if (!pipeline.TryGet<string>(ContextKeys.RunId, out var runId) || string.IsNullOrEmpty(runId)) return;
        try
        {
            await events.PublishAsync(new L1StepDetailEvent(runId, runContext.CurrentStepIndex ?? 0, Origin, line, DateTimeOffset.UtcNow), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogDebug(ex, "Run {RunId}: the connection line could not be shown", runId);
        }
    }
}
