using System.Text.Json;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Deployment;
using AgentSmith.Domain.Models;

namespace AgentSmith.Application.Services.DeployWatch;

/// <summary>2026-12-20-7534i: the deploy-watch run's closing step — the master's signatures are kept on the deploy record,
/// where the follow proposes fixes from them, and become the run's result. An answer with no signatures list fails the run.
/// </summary>
public sealed class CollectDeployWatchFindingHandler(IDeployWatchFindings? findings = null) : ICommandHandler<CollectDeployWatchFindingContext>
{
    public const string NoFinding = "The deploy-watch master answered no finding: one JSON object with a signatures list.";

    public async Task<CommandResult> ExecuteAsync(CollectDeployWatchFindingContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        var pipeline = context.Pipeline;
        if (Read(pipeline.TryGet<string>(ContextKeys.MasterAnswer, out var a) ? a : null) is not { } finding)
            return CommandResult.Fail(NoFinding);
        pipeline.Set(ContextKeys.DeployWatchFinding, finding);
        if (findings is not null && pipeline.Text(ContextKeys.DeployWatchRecord) is { } record)
            await findings.SaveAsync(record, finding, cancellationToken);
        var runId = pipeline.TryGet<string>(ContextKeys.RunId, out var id) && !string.IsNullOrEmpty(id) ? id : "run";
        return CommandResult.Ok(finding.Render(runId));
    }

    /// <summary>The finding in a master's answer — its outermost JSON object; null when there is none or it lists no signatures.
    /// </summary>
    public static DeployWatchFinding? Read(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer)) return null;
        var (start, end) = (answer.IndexOf('{'), answer.LastIndexOf('}'));
        if (start < 0 || end <= start) return null;
        try
        {
            var raw = JsonSerializer.Deserialize<DeployWatchFinding>(answer[start..(end + 1)], new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return raw?.Signatures is null ? null : raw with
            {
                Signatures = [.. raw.Signatures.Where(s => !string.IsNullOrWhiteSpace(s.Signature)).Select(s => s with
                {
                    Spec = string.IsNullOrWhiteSpace(s.Spec) ? null : s.Spec.Trim(), Confidence = s.Confidence?.Trim() ?? "low",
                    Evidence = s.Evidence ?? [], Files = s.Files ?? [],
                })],
            };
        }
        catch (JsonException) { return null; }
    }
}
