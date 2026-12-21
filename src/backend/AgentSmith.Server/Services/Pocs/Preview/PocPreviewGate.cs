using AgentSmith.Application.Services;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Lifecycle;

namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: the one serialisation of a PoC's preview runs, apart from its own runs (<see cref="PocRunGate"/>): the
/// run id is minted, the repository takes a slot (a wake), claims the preview row's RunId (2026-12-21-20d2) and writes the queued row in one
/// transaction, and only then is the run dispatched in the PoC's project with string seeds. 2026-12-20-7534j: a ticket branch
/// preview's run is claimed on its Previews row the same way, bounded per project too, and dispatched in its project with a
/// PreviewId seed.
/// </summary>
internal sealed class PocPreviewGate(
    PocPreviewGateRepository gate, PocRunGateRepository runs, QueuedRunDispatch dispatch, TimeProvider clock, ILogger<PocPreviewGate> logger)
{
    /// <summary>The preview run of <paramref name="poc"/> still under way, or null.</summary>
    public Task<string?> LiveRunAsync(Poc poc, CancellationToken ct) => LiveRunAsync(poc.Preview, ct);

    /// <summary>2026-12-20-7534j: the preview run of the row <paramref name="preview"/> still under way, or null.</summary>
    public async Task<string?> LiveRunAsync(Infrastructure.Persistence.Entities.Preview? preview, CancellationToken ct) =>
        preview?.RunId is { } runId && await runs.IsLiveAsync(runId, RunLivenessReaper.StaleAfter, ct) ? runId : null;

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

    /// <summary>2026-12-20-7534j: a ticket branch preview's run on its row <paramref name="branch"/>, in its project.</summary>
    public async Task<(string? RunId, PocPreviewClaim Claim)> QueueAsync(
        Infrastructure.Persistence.Entities.Preview branch, string pipeline, string actor, string? origin, PreviewBounds bounds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(branch);
        var runId = RunIdGenerator.Generate(clock.GetUtcNow());
        var project = branch.Project ?? throw new InvalidOperationException($"Preview {branch.Id} is not a ticket branch preview");
        var claim = await gate.ClaimAsync(new PreviewId(branch.Id), new PocClaimRequest(0, runId, project, pipeline, [],
            $"starting — {pipeline} of {branch.Key}", RunLivenessReaper.StaleAfter), pipeline == PipelinePresets.PocPreviewWakeName, bounds, ct);
        if (!claim.Won) return (null, claim);
        await dispatch.DispatchAsync(new PipelineRequest(project, pipeline, TicketId: null, Headless: true, RunId: runId,
            Context: Seeds(ContextKeys.PreviewId, branch.Id, actor, origin)), ct);
        logger.LogInformation("{Pipeline} of the preview of ticket {Project}/{Ticket} queued (run {RunId})", pipeline, project, branch.Ticket, runId);
        return (runId, claim);
    }

    /// <summary>The seeds of a preview run — strings only, so the request survives the queue.</summary>
    public static Dictionary<string, object> Seeds(long pocId, string actor, string? origin) => Seeds(ContextKeys.PocId, pocId, actor, origin);

    private static Dictionary<string, object> Seeds(string key, long id, string actor, string? origin)
    {
        var seeds = new Dictionary<string, object>
        {
            [key] = id.ToString(System.Globalization.CultureInfo.InvariantCulture), [ContextKeys.PocActor] = actor,
        };
        if (!string.IsNullOrWhiteSpace(origin)) seeds[ContextKeys.PocPreviewOrigin] = origin;
        return seeds;
    }
}
