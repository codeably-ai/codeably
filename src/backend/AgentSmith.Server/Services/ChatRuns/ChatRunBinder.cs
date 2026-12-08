using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Models;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Server.Services.ChatRuns;

/// <summary>
/// 2026-12-06-d153e: binds each run on a ticket a chat-linked conversation follows, started after the thread was linked,
/// to that thread — once: the binding is insert-if-absent on the run id, so two replicas' passes bind it one time. The
/// runs are found for every followed ticket in one read; a run on a ticket two threads follow goes to the older link.
/// </summary>
public sealed class ChatRunBinder(
    IServiceScopeFactory scopes, IChatRunBindingStore bindings, ILogger<ChatRunBinder> logger)
{
    public async Task BindAsync(CancellationToken ct)
    {
        var watches = await WatchesAsync(ct);
        if (watches.Count == 0) return;
        var runs = await bindings.ListUnboundRunsAsync(
            [.. watches.Select(w => w.Project).Distinct()], [.. watches.Select(w => w.TicketId).Distinct()], ct);
        foreach (var run in runs)
        {
            if (watches.FirstOrDefault(w => w.Covers(run)) is not { } watch) continue;
            if (await bindings.TryBindAsync(Fact(run, watch.Link), ct))
                logger.LogInformation("Run {RunId} on {Ticket} bound to chat thread {Platform} {ThreadId}",
                    run.RunId, run.TicketId, watch.Link.Platform, watch.Link.ThreadId);
        }
    }

    private async Task<IReadOnlyList<ChatRunWatch>> WatchesAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var watches = await scope.ServiceProvider.GetRequiredService<ChatRunFollowedTickets>().ListAsync(ct);
        return [.. watches.OrderBy(w => w.Link.Id)];
    }

    private static ChatRunBindingFact Fact(ChatRunCandidate run, ChatThreadLink link) =>
        new(run.RunId, link.Platform, link.ChannelId, link.ThreadId, link.LinkedBy, link.ReplyEndpoint, run.StartedAt);
}
