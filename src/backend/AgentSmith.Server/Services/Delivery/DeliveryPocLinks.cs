using System.Security.Claims;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Models;
using AgentSmith.Server.Services.Pocs;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Server.Services.Tickets;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the PoCs the caller sees (<see cref="PocVisibility"/>) and the runs that belong to each — a deploy or
/// publish by the existing rule (an audit entry's RunId, a revision's RunId, Poc.LastRunId), a build turn by the PoC
/// conversation's transcript turn that carries its RunId. The person who started it: the audit entry's actor (the
/// 'deployed' entry first), else the revision's importer; for a build turn the author of the person's turn it answered.
/// A principal is named as the PoC names its owner or co-maker. A retried revision's earlier run that wrote no audit
/// entry is not found; a turn before shape_poc has no PoC.
/// </summary>
internal sealed class DeliveryPocLinks(PocVisibility visibility, DeliveryPocLinkRepository links, TicketProjects projects)
{
    public async Task<DeliveryPocMap> ReadAsync(ClaimsPrincipal user, CancellationToken ct)
    {
        var pocs = (await visibility.RowsAsync(user, projects.Config(), ct)).ToDictionary(p => p.Id);
        if (pocs.Count == 0) return DeliveryPocMap.Empty;
        var runs = new Dictionary<string, DeliveryPocRun>(StringComparer.Ordinal);
        var named = (await links.RunLinksAsync(pocs.Keys, ct)).Where(l => pocs.ContainsKey(l.PocId))
            .OrderBy(l => l.Act == PocActs.Deployed ? 0 : l.Act is null ? 2 : 1);
        foreach (var link in named) runs.TryAdd(link.RunId, new(link.PocId, NameOf(pocs[link.PocId], link.Actor)));
        foreach (var poc in pocs.Values.Where(p => p.LastRunId is not null)) runs.TryAdd(poc.LastRunId!, new(poc.Id, null));
        foreach (var conversation in await links.ConversationsAsync(pocs.Keys, ct))
            foreach (var (runId, author) in TurnsOf(conversation.TranscriptJson))
                runs.TryAdd(runId, new(conversation.PocId, author));
        return new DeliveryPocMap(pocs, runs);
    }

    private static IEnumerable<(string RunId, string? Author)> TurnsOf(string transcriptJson)
    {
        string? author = null;
        foreach (var turn in SpecDialogSessionMapper.ReadTranscript(transcriptJson))
        {
            if (turn.Role == TranscriptRole.User && !string.IsNullOrWhiteSpace(turn.Author)) author = turn.Author;
            if (!string.IsNullOrWhiteSpace(turn.RunId)) yield return (turn.RunId, author);
        }
    }

    private static string NameOf(Poc poc, string principal)
    {
        if (principal == poc.Owner && !string.IsNullOrWhiteSpace(poc.OwnerName)) return poc.OwnerName;
        var maker = poc.Makers.FirstOrDefault(m => m.Principal == principal && !string.IsNullOrWhiteSpace(m.Name));
        return maker?.Name ?? principal;
    }
}
