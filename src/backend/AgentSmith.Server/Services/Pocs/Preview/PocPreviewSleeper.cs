using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Lifecycle;
using AgentSmith.Server.Services.Previews;

namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: one pass over the previews holding a slot. It recounts PocPreviewSlots from the Previews rows (2026-12-21-20d2) — a preview
/// waking longer than pocs.preview.wake_deadline_seconds without a live run counts as asleep — and queues poc-preview-sleep
/// for every preview idle longer than pocs.preview.idle_seconds, for every failed wake, and for such a stale wake, each
/// through the preview gate. An up preview it leaves awake, with no preview run under way, is rendered again when its last
/// render is stale (<see cref="PocPreviewWakeLauncher.RefreshAsync"/>: an address change whose re-render lost its claim).
/// The recount is written only when the counter still holds what it held before the Previews rows were read, so a slot taken or
/// given back meanwhile is never overwritten; the next pass recounts then. It writes nothing on a PoC itself: the runs do.
/// 2026-12-20-7534j: ticket branch previews too — through their rows (<see cref="TicketPreviewLauncher"/>), and every
/// project's counter of them recounted the same way.
/// </summary>
internal sealed class PocPreviewSleeper(
    PocPreviewRepository previews, PocPreviewSlotRepository slots, PocRunGateRepository runs, PocRepository pocs, PocPreviewGate gate,
    PocPreviewWakeLauncher launcher, PreviewPlaceRepository branches, TicketPreviewLauncher tickets, TimeProvider clock,
    ILogger<PocPreviewSleeper> logger)
{
    public const string Actor = "poc-preview-sleeper";

    /// <summary>Runs one pass; how many sleep runs it started.</summary>
    public async Task<int> RunAsync(PocPreviewConfig config, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(config);
        var now = clock.GetUtcNow().UtcTicks;
        var (idleBefore, wakingBefore) = (now - TimeSpan.FromSeconds(config.IdleSeconds).Ticks, now - TimeSpan.FromSeconds(config.WakeDeadlineSeconds).Ticks);
        var (asleep, up, holding) = (new List<PocPreviewHolder>(), new List<PocPreviewHolder>(), new List<PocPreviewHolder>());
        var before = await slots.AwakeAsync(ct);
        var projectsBefore = await slots.ProjectsAsync(ct);
        foreach (var holder in await previews.HoldersAsync(ct))
        {
            var live = holder.PreviewRunId is { } run && await runs.IsLiveAsync(run, RunLivenessReaper.StaleAfter, ct);
            var stale = PocPreviewStates.IsWaking(holder.State) && (holder.ActiveAtTicks ?? 0) < wakingBefore && !live; // 2026-12-10-0bcea: a syncing one too
            if (!stale) holding.Add(holder);
            if (!live && (stale || holder.State == PocPreviewStates.Failed || (PocPreviewStates.IsUp(holder.State) && (holder.ActiveAtTicks ?? 0) < idleBefore)))
                asleep.Add(holder);
            else if (!live && PocPreviewStates.IsUp(holder.State)) up.Add(holder);
        }
        await RecountAsync(before, projectsBefore, holding, ct);
        var started = 0;
        foreach (var holder in asleep) if (await SleepAsync(holder, ct)) started++;
        foreach (var holder in up) await RefreshAsync(holder, ct);
        return started;
    }

    private async Task RecountAsync(int before, IReadOnlyDictionary<string, int> projectsBefore, List<PocPreviewHolder> holding, CancellationToken ct)
    {
        if (!await slots.SetAsync(before, holding.Count, ct))
            logger.LogInformation("The preview slot count moved during the recount; the next pass recounts it");
        foreach (var (project, count) in projectsBefore)
            if (!await slots.SetAsync(count, holding.Count(h => h.PocId is null && h.Project == project), ct, project))
                logger.LogInformation("The preview slot count of project {Project} moved during the recount; the next pass recounts it", project);
    }

    private async Task<bool> SleepAsync(PocPreviewHolder holder, CancellationToken ct)
    {
        if (holder.PocId is null)
        {
            if (await branches.BranchAsync(holder.Id, ct) is not { } row) return false;
            var (branchRun, branchClaim) = await gate.QueueAsync(row, PipelinePresets.PocPreviewSleepName, Actor, null, new PreviewBounds(null), ct);
            if (branchRun is null) logger.LogInformation("The preview of ticket {Project}/{Ticket} was not put to sleep: run {RunId} holds it", row.Project, row.Ticket, branchClaim.LiveRunId);
            return branchRun is not null;
        }
        if (await pocs.FindAsync(holder.PocId.Value, ct) is not { } poc) return false;
        var (runId, claim) = await gate.QueueAsync(poc, PipelinePresets.PocPreviewSleepName, PocPreviewGate.Seeds(poc.Id, Actor, null), null, ct);
        if (runId is null) logger.LogInformation("The preview of PoC {PocId} was not put to sleep: run {RunId} holds it", poc.Id, claim.LiveRunId);
        return runId is not null;
    }

    private async Task RefreshAsync(PocPreviewHolder holder, CancellationToken ct)
    {
        if (holder.PocId is { } pocId)
        {
            if (await pocs.FindAsync(pocId, ct) is { } poc) await launcher.RefreshAsync(poc, Actor, null, ct);
        }
        else if (await branches.BranchAsync(holder.Id, ct) is { } row) await tickets.RefreshAsync(row, Actor, null, false, ct);
    }
}
