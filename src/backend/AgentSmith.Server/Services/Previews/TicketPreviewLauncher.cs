using AgentSmith.Application.Services.Pocs.Preview;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Pocs.Import;
using AgentSmith.Server.Services.Pocs.Preview;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Previews;

/// <summary>
/// 2026-12-20-7534j: wakes a ticket's branch preview, as <see cref="PocPreviewWakeLauncher"/> wakes a PoC's — an up one is
/// only marked active (unless the reader asks for the latest head, which wakes it again at the branch head), a waking one
/// answers its run; otherwise its row is created on the first wake, a slot of pocs.preview.max_awake and of
/// pocs.preview.max_awake_per_project is taken and poc-preview-wake queued through the preview gate. A branch that does not
/// exist is refused, named. Every request remembers the dashboard origin and renders an up preview again when its last
/// render is not what a render gives now.
/// </summary>
internal sealed class TicketPreviewLauncher(
    TicketPreviewPlaces places, PocPreviewRowRepository rows, PreviewPlaceRepository branches, PocPreviewRepository previews,
    PocPreviewGate gate, TicketProjects projects, PocPreviewFrame frame)
{
    public async Task<(TicketPreviewAnswer? Answer, PocRefusal? Refusal)> WakeAsync(
        string project, string ticketId, string actor, string? origin, bool latest, CancellationToken ct)
    {
        var (place, refused) = places.Of(project, ticketId);
        if (place is null) return (null, refused);
        if (await places.BranchRefusalAsync(place, ct) is { } absent) return (null, absent);
        var row = await branches.BranchAsync(await rows.EnsureBranchAsync(place, ct), ct)
            ?? throw new InvalidOperationException($"The preview row of ticket {project}/{ticketId} was not read back");
        row = await RememberAsync(row, origin, ct);
        if (PocPreviewStates.IsUp(row.State) && !latest)
        {
            await previews.TouchAsync(new PreviewId(row.Id), ct);
            await RerenderWhenStaleAsync(row, actor, ct);
            return (Answer(row, null), null);
        }
        if (await gate.LiveRunAsync(row, ct) is { } live && (PocPreviewStates.IsWaking(row.State) || latest))
            return (Answer(row, live), null);
        return await QueueAsync(row, actor, origin, ct);
    }

    /// <summary>The ticket's preview as it stands; null when the ticket has none (no block, never woken).</summary>
    public async Task<(TicketPreviewAnswer? Answer, PocRefusal? Refusal)> StateAsync(string project, string ticketId, CancellationToken ct)
    {
        var (place, refused) = places.Of(project, ticketId);
        if (place is null) return (null, refused);
        var row = await branches.BranchAsync(project, ticketId, ct);
        return (row is null ? new TicketPreviewAnswer(project, ticketId, place.Branch, null, null) : Answer(row, await gate.LiveRunAsync(row, ct)), null);
    }

    /// <summary>The page's heartbeat and the sleeper's pass: remembers the origin, marks an up preview active when
    /// <paramref name="touch"/>, and renders it again when its last render is stale.</summary>
    public async Task RefreshAsync(Preview row, string actor, string? origin, bool touch, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(row);
        row = await RememberAsync(row, origin, ct);
        if (touch) await previews.TouchAsync(new PreviewId(row.Id), ct);
        if (PocPreviewStates.IsUp(row.State)) await RerenderWhenStaleAsync(row, actor, ct);
    }

    /// <summary>What a wake would render now, '&lt;host&gt; &lt;frame ancestors&gt; ' (no variables); null when the target is
    /// gone or has no domain.</summary>
    public string? RenderNow(Preview row) =>
        Target(row)?.HostOf(PocPreviewNames.Address(row.Key ?? string.Empty)) is { } host
            ? PocPreviewFrame.Rendered(host, frame.AncestorsFor(row.Origin), string.Empty) : null;

    public PocTargetConfig? Target(Preview row) =>
        projects.Config().Pocs.Targets.FirstOrDefault(t => string.Equals(t.Name, row.Target, StringComparison.OrdinalIgnoreCase));

    private async Task<Preview> RememberAsync(Preview row, string? origin, CancellationToken ct)
    {
        if (PocPreviewFrame.OriginOf(origin) is not { } asked || asked == row.Origin) return row;
        await previews.RememberOriginAsync(new PreviewId(row.Id), asked, ct);
        row.Origin = asked;
        return row;
    }

    private async Task RerenderWhenStaleAsync(Preview row, string actor, CancellationToken ct)
    {
        if (RenderNow(row) is not { } now || now == row.Rendered || await gate.LiveRunAsync(row, ct) is not null) return;
        await QueueAsync(row, actor, null, ct);
    }

    private async Task<(TicketPreviewAnswer?, PocRefusal?)> QueueAsync(Preview row, string actor, string? origin, CancellationToken ct)
    {
        var preview = projects.Config().Pocs.Preview;
        var (runId, claim) = await gate.QueueAsync(row, PipelinePresets.PocPreviewWakeName, actor, origin,
            new PreviewBounds(preview.MaxAwake, preview.MaxAwakePerProject), ct);
        if (runId is not null) return (Answer(row, runId) with { State = PocPreviewStates.Waking }, null);
        if (claim.Full) return (null, PocRefusal.Conflict(PocPreviewWakeLauncher.Full(preview.MaxAwake!.Value)));
        if (claim.ProjectFull) return (null, PocRefusal.Conflict(ProjectFull(row.Project!, preview.MaxAwakePerProject!.Value)));
        return (null, PocRefusal.Conflict($"A preview run of ticket {row.Project}/{row.Ticket} is in progress (run {claim.LiveRunId}); "
            + "open it again once it has ended."));
    }

    public static string ProjectFull(string project, int max) =>
        $"{max} ticket previews of project '{project}' are awake, which is pocs.preview.max_awake_per_project ({max}): one project's "
        + $"readers may not take every dev pod the installation has room for. One sleeps after pocs.preview.idle_seconds without "
        + $"activity; open this one then, or raise {PocPreviewConfig.MaxAwakePerProjectKey}.";

    private static TicketPreviewAnswer Answer(Preview row, string? runId) =>
        new(row.Project!, row.Ticket!, row.Branch!, row.State, runId);
}
