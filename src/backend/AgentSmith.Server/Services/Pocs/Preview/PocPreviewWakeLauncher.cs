using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Acts;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Pocs.Preview;

/// <summary>
/// 2026-12-07-77d3e: wakes a PoC's preview — an awake one is only marked active, a waking one answers its run; otherwise a
/// slot of pocs.preview.max_awake is taken and poc-preview-wake queued through the preview gate. A wake beyond the bound is
/// refused naming the value, the reason and the key. <see cref="RerenderAsync"/> wakes an up preview again after its
/// address changed, so it is rendered at the new host.
/// </summary>
internal sealed class PocPreviewWakeLauncher(PocPreviewGate gate, PocPreviewRepository previews, TicketProjects projects)
{
    public async Task<(PocPreviewAnswer? Answer, PocRefusal? Refusal)> WakeAsync(Poc poc, string actor, string? origin, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var pocs = projects.Config().Pocs;
        if (!pocs.Targets.Any(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)))
            return (null, PocRefusal.Conflict($"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds."));
        if (PocActSubjects.Map(poc).IsDeletePending)
            return (null, PocRefusal.Conflict($"The deployment of '{poc.Name}' is being deleted; its preview cannot wake."));
        if (PocPreviewStates.IsUp(poc.PreviewState))
        {
            await previews.TouchAsync(poc.Id, ct);
            return (new PocPreviewAnswer(poc.Id, poc.PreviewState, null), null);
        }
        if (await gate.LiveRunAsync(poc, ct) is { } live && poc.PreviewState == PocPreviewStates.Waking)
            return (new PocPreviewAnswer(poc.Id, poc.PreviewState, live), null);
        return await QueueAsync(poc, actor, origin, pocs.Preview, ct);
    }

    /// <summary>Renders an up preview again (an address change); nothing for a preview that is not up.</summary>
    public async Task RerenderAsync(Poc poc, string actor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        if (PocPreviewStates.IsUp(poc.PreviewState)) await QueueAsync(poc, actor, null, projects.Config().Pocs.Preview, ct);
    }

    private async Task<(PocPreviewAnswer?, PocRefusal?)> QueueAsync(Poc poc, string actor, string? origin, PocPreviewConfig preview, CancellationToken ct)
    {
        var (runId, claim) = await gate.QueueAsync(poc, PipelinePresets.PocPreviewWakeName, PocPreviewGate.Seeds(poc.Id, actor, origin), preview.MaxAwake, ct);
        if (runId is not null) return (new PocPreviewAnswer(poc.Id, PocPreviewStates.Waking, runId), null);
        if (claim.Full) return (null, PocRefusal.Conflict(Full(preview.MaxAwake!.Value)));
        return (null, PocRefusal.Conflict($"A preview run of '{poc.Name}' is in progress (run {claim.LiveRunId}); wake it again once it has ended."));
    }

    public static string Full(int max) =>
        $"{max} previews are awake on this installation, which is pocs.preview.max_awake ({max}): the cluster has room for that "
        + $"many dev pods at once. One sleeps after pocs.preview.idle_seconds without activity; wake this one then, or raise {PocPreviewConfig.MaxAwakeKey}.";
}
