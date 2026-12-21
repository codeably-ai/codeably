using AgentSmith.Application.Services;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Lifecycle;

namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the one serialisation of a PoC's preview runs, apart from its own runs (<see cref="PocRunGate"/>): the
/// run id is minted, the repository takes a slot (a wake), claims the preview row's RunId (2026-12-21-20d2) and writes the queued row in one
/// transaction, and only then is the run dispatched in the PoC's project with string seeds.
/// </summary>
internal sealed class PocPreviewGate(
    PocPreviewGateRepository gate, PocRunGateRepository runs, QueuedRunDispatch dispatch, TimeProvider clock, ILogger<PocPreviewGate> logger)
{
    /// <summary>The preview run of <paramref name="poc"/> still under way, or null.</summary>
    public async Task<string?> LiveRunAsync(Poc poc, CancellationToken ct) =>
        poc.Preview?.RunId is { } runId && await runs.IsLiveAsync(runId, RunLivenessReaper.StaleAfter, ct) ? runId : null;

    public async Task<(string? RunId, PocPreviewClaim Claim)> QueueAsync(
        Poc poc, string pipeline, Dictionary<string, object> seeds, int? maxAwake, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var runId = RunIdGenerator.Generate(clock.GetUtcNow());
        var wake = pipeline == PipelinePresets.PocPreviewWakeName;
        var claim = await gate.ClaimAsync(new PocClaimRequest(poc.Id, runId, poc.Project, pipeline, [], $"starting — {pipeline} of {poc.Name}",
            RunLivenessReaper.StaleAfter), wake, maxAwake, ct);
        if (!claim.Won) return (null, claim);
        await dispatch.DispatchAsync(new PipelineRequest(poc.Project, pipeline, TicketId: null, Headless: true, RunId: runId, Context: seeds), ct);
        logger.LogInformation("{Pipeline} of PoC {PocId} queued (run {RunId})", pipeline, poc.Id, runId);
        return (runId, claim);
    }

    /// <summary>The seeds of a preview run — strings only, so the request survives the queue.</summary>
    public static Dictionary<string, object> Seeds(long pocId, string actor, string? origin)
    {
        var seeds = new Dictionary<string, object>
        {
            [ContextKeys.PocId] = pocId.ToString(System.Globalization.CultureInfo.InvariantCulture), [ContextKeys.PocActor] = actor,
        };
        if (!string.IsNullOrWhiteSpace(origin)) seeds[ContextKeys.PocPreviewOrigin] = origin;
        return seeds;
    }
}
