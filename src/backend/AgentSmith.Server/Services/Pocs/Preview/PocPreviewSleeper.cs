using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Lifecycle;

namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: one pass over the previews holding a slot. It recounts PocPreviewSlots from the Previews rows (2026-12-21-20d2) — a preview
/// waking longer than pocs.preview.wake_deadline_seconds without a live run counts as asleep — and queues poc-preview-sleep
/// for every preview idle longer than pocs.preview.idle_seconds, for every failed wake, and for such a stale wake, each
/// through the preview gate. An up preview it leaves awake, with no preview run under way, is rendered again when its last
/// render is stale (<see cref="PocPreviewWakeLauncher.RefreshAsync"/>: an address change whose re-render lost its claim).
/// The recount is written only when the counter still holds what it held before the Previews rows were read, so a slot taken or
/// given back meanwhile is never overwritten; the next pass recounts then. It writes nothing on a PoC itself: the runs do.
/// </summary>
internal sealed class PocPreviewSleeper(
    PocPreviewRepository previews, PocPreviewSlotRepository slots, PocRunGateRepository runs, PocRepository pocs, PocPreviewGate gate,
    PocPreviewWakeLauncher launcher, TimeProvider clock, ILogger<PocPreviewSleeper> logger)
{
    public const string Actor = "poc-preview-sleeper";

    /// <summary>Runs one pass; how many sleep runs it started.</summary>
    public async Task<int> RunAsync(PocPreviewConfig config, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(config);
        var now = clock.GetUtcNow().UtcTicks;
        var (idleBefore, wakingBefore) = (now - TimeSpan.FromSeconds(config.IdleSeconds).Ticks, now - TimeSpan.FromSeconds(config.WakeDeadlineSeconds).Ticks);
        var (holding, asleep, up) = (0, new List<PocPreviewHolder>(), new List<PocPreviewHolder>());
        var before = await slots.AwakeAsync(ct);
        foreach (var holder in await previews.HoldersAsync(ct))
        {
            var live = holder.PreviewRunId is { } run && await runs.IsLiveAsync(run, RunLivenessReaper.StaleAfter, ct);
            var stale = PocPreviewStates.IsWaking(holder.State) && (holder.ActiveAtTicks ?? 0) < wakingBefore && !live; // 2026-12-10-0bcea: a syncing one too
            if (!stale) holding++;
            if (!live && (stale || holder.State == PocPreviewStates.Failed || (PocPreviewStates.IsUp(holder.State) && (holder.ActiveAtTicks ?? 0) < idleBefore)))
                asleep.Add(holder);
            else if (!live && PocPreviewStates.IsUp(holder.State)) up.Add(holder);
        }
        if (!await slots.SetAsync(before, holding, ct))
            logger.LogInformation("The preview slot count moved during the recount; the next pass recounts it");
        var started = 0;
        foreach (var holder in asleep) if (await SleepAsync(holder, ct)) started++;
        foreach (var holder in up)
            if (await pocs.FindAsync(holder.PocId, ct) is { } poc) await launcher.RefreshAsync(poc, Actor, null, ct);
        return started;
    }

    private async Task<bool> SleepAsync(PocPreviewHolder holder, CancellationToken ct)
    {
        if (await pocs.FindAsync(holder.PocId, ct) is not { } poc) return false;
        var (runId, claim) = await gate.QueueAsync(poc, PipelinePresets.PocPreviewSleepName, PocPreviewGate.Seeds(poc.Id, Actor, null), null, ct);
        if (runId is null) logger.LogInformation("The preview of PoC {PocId} was not put to sleep: run {RunId} holds it", poc.Id, claim.LiveRunId);
        return runId is not null;
    }
}
