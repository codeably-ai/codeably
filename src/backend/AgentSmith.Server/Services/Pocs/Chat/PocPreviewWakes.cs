using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Preview;

namespace AgentSmith.Server.Services.Pocs.Chat;

/// <summary>2026-12-07-77d3f: a PoC conversation's wake of its preview — the preview gate's own wake (a slot of
/// pocs.preview.max_awake, a queued poc-preview-wake), answered as a sentence for the turn.</summary>
internal sealed class PocPreviewWakes(PocRepository pocs, PocPreviewWakeLauncher launcher) : IPocPreviewWakes
{
    public async Task<string> WakeAsync(long pocId, string actor, CancellationToken ct)
    {
        if (await pocs.FindAsync(pocId, ct) is not { } poc) return $"No PoC {pocId} exists, so no preview wakes.";
        var (answer, refusal) = await launcher.WakeAsync(poc, actor, null, ct);
        if (refusal is not null) return $"The preview did not wake: {refusal.Reason}";
        return PocPreviewStates.IsUp(answer!.State) ? "The preview is up." : $"The preview is waking (run {answer.RunId}).";
    }
}
