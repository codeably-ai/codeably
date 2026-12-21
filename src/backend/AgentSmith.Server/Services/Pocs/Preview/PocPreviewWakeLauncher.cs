using AgentSmith.Application.Services.Pocs.Preview;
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
/// address changed, so it is rendered at the new host. After the code review of PR #1132: every request of the workspace
/// remembers its dashboard origin on the PoC (<see cref="RefreshAsync"/>), so a wake the chat starts frames for it too, and
/// an up preview whose last render differs from what a render gives now (another origin, another address, a re-render
/// that lost its claim) is rendered again — by the workspace's request or by the sleeper's next pass. 2026-12-14-666cd: what a
/// render gives now includes the PoC's variables stamp, so a variable change renders an up preview again too.
/// </summary>
internal sealed class PocPreviewWakeLauncher(
    PocPreviewGate gate, PocPreviewRepository previews, TicketProjects projects, PocPreviewFrame frame, PocVariablesStamp stamp,
    ILogger<PocPreviewWakeLauncher> logger)
{
    public async Task<(PocPreviewAnswer? Answer, PocRefusal? Refusal)> WakeAsync(Poc poc, string actor, string? origin, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        await RememberAsync(poc, origin, ct);
        var pocs = projects.Config().Pocs;
        if (!pocs.Targets.Any(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase)))
            return (null, PocRefusal.Conflict($"'{poc.Name}' names the target '{poc.Target}', which pocs.targets no longer holds."));
        if (PocActSubjects.Map(poc).IsDeletePending)
            return (null, PocRefusal.Conflict($"The deployment of '{poc.Name}' is being deleted; its preview cannot wake."));
        if (PocPreviewStates.IsUp(poc.Preview?.State))
        {
            await previews.TouchAsync(poc.Id, ct);
            await RerenderWhenStaleAsync(poc, actor, ct);
            return (new PocPreviewAnswer(poc.Id, poc.Preview?.State, null), null);
        }
        if (await gate.LiveRunAsync(poc, ct) is { } live && PocPreviewStates.IsWaking(poc.Preview?.State)) // 2026-12-10-0bcea: syncing too
            return (new PocPreviewAnswer(poc.Id, poc.Preview?.State, live), null);
        return await QueueAsync(poc, actor, origin, pocs.Preview, ct);
    }

    /// <summary>2026-12-10-1df7: a PoC shaped in a chat and never woken has no version on its branch until its seed writes
    /// one, and the seed wakes it then; a wake asked before that would read a branch that does not exist yet and fail.</summary>
    public static bool AwaitsFirstVersion(Poc poc)
    {
        ArgumentNullException.ThrowIfNull(poc);
        return poc.State == PocStates.Drafting && poc.Preview?.State is null;
    }

    /// <summary>Renders an up preview again (an address change); nothing for a preview that is not up. A lost claim (a
    /// preview run under way) is left to the sleeper's next pass, which finds the render stale and renders it again.</summary>
    public async Task RerenderAsync(Poc poc, string actor, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        if (!PocPreviewStates.IsUp(poc.Preview?.State)) return;
        var (answer, refusal) = await QueueAsync(poc, actor, null, projects.Config().Pocs.Preview, ct);
        if (answer is null)
            logger.LogInformation("The preview of PoC {PocId} is rendered again at the sleeper's next pass: {Refusal}", poc.Id, refusal?.Reason);
    }

    /// <summary>The workspace's url and touch requests, and the sleeper's pass: remembers the dashboard origin asked from and
    /// renders an up preview again when its last render is not what a render gives now.</summary>
    public async Task RefreshAsync(Poc poc, string actor, string? origin, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        await RememberAsync(poc, origin, ct);
        if (PocPreviewStates.IsUp(poc.Preview?.State)) await RerenderWhenStaleAsync(poc, actor, ct);
    }

    /// <summary>What a wake would render now, '&lt;host&gt; &lt;frame ancestors&gt; &lt;variables stamp&gt;'; null when the target is
    /// gone or has no domain.</summary>
    public async Task<string?> RenderNowAsync(Poc poc, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(poc);
        var host = projects.Config().Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, poc.Target, StringComparison.OrdinalIgnoreCase))
            ?.HostOf(PocPreviewNames.Address(poc.Address));
        return host is null ? null : PocPreviewFrame.Rendered(host, frame.AncestorsFor(poc.Preview?.Origin), await stamp.OfAsync(poc.Id, ct));
    }

    private async Task RememberAsync(Poc poc, string? origin, CancellationToken ct)
    {
        if (PocPreviewFrame.OriginOf(origin) is not { } asked || asked == poc.Preview?.Origin) return;
        await previews.RememberOriginAsync(poc.Id, asked, ct);
        (poc.Preview ??= new Infrastructure.Persistence.Entities.Preview { PocId = poc.Id }).Origin = asked; // 2026-12-21-20d2: the store created the row
    }

    private async Task RerenderWhenStaleAsync(Poc poc, string actor, CancellationToken ct)
    {
        if (await RenderNowAsync(poc, ct) is not { } now || now == poc.Preview?.Rendered || await gate.LiveRunAsync(poc, ct) is not null) return;
        await RerenderAsync(poc, actor, ct);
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
