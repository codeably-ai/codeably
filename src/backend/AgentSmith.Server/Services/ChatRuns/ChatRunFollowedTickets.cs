using AgentSmith.Application.Services.Filing;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.Services.ChatRuns;

/// <summary>
/// 2026-12-06-d153e: the tickets each open chat-linked conversation follows — the ones its latest filing created, or
/// when it filed nothing the ticket it is bound to; the same tickets its dashboard pane follows. Earlier filings of the
/// conversation are not kept, so their tickets are not followed.
/// </summary>
public sealed class ChatRunFollowedTickets(
    ChatThreadLinkRepository links, SpecDialogTicketTextRepository ticketText, SpecDialogLatestOutcomeStore latest)
{
    public async Task<IReadOnlyList<ChatRunWatch>> ListAsync(CancellationToken ct)
    {
        var open = await links.ListOpenAsync(ct);
        var filings = open.ToDictionary(o => o.Link.Id, o => latest.FilingOf(o.Session));
        var unfiled = open.Where(o => filings[o.Link.Id] is null && o.Session.TicketKey is not null)
            .Select(o => o.Session.SessionId).ToList();
        var bound = await ticketText.TicketIdsForAsync(unfiled, ct);
        return [.. open.SelectMany(o => Watches(o, filings[o.Link.Id], bound)).Distinct()];
    }

    // A ticket without id or project predates 2026-09-17-042eg; a slice record is no work a run picks up.
    private static IEnumerable<ChatRunWatch> Watches(
        ChatThreadLinkSession open, SpecDialogFiling? filing, IReadOnlyDictionary<string, string> bound)
    {
        if (filing is not null)
            return filing.Filed
                .Where(t => t.TicketId is not null && t.Project is not null && t.Start?.State != FiledStartState.Record)
                .Select(t => new ChatRunWatch(open.Link, t.Project!, t.TicketId!));
        return bound.TryGetValue(open.Session.SessionId, out var ticketId)
            ? [new ChatRunWatch(open.Link, open.Session.Project, ticketId)]
            : [];
    }
}
