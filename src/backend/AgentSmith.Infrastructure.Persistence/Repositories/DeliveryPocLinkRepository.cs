using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cf: what ties runs to the PoCs the delivery page shows — the rule PocRepository.NamesRunAsync applies
/// one run at a time (a revision's RunId, an audit entry's RunId; Poc.LastRunId is on the row the caller holds), read
/// set-wise; and the PoCs' conversations, whose transcript turns name the poc-build runs.
/// </summary>
public sealed class DeliveryPocLinkRepository(IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<DeliveryPocRunLink>> RunLinksAsync(IReadOnlyCollection<long> pocIds, CancellationToken ct)
    {
        if (pocIds.Count == 0) return [];
        long[] ids = [.. pocIds];
        var audited = await unitOfWork.Set<PocAuditEntry>().AsNoTracking()
            .Where(e => ids.Contains(e.PocId) && e.RunId != null)
            .Select(e => new DeliveryPocRunLink(e.PocId, e.RunId!, e.Actor, e.Act)).ToListAsync(ct);
        var revisions = await unitOfWork.Set<PocRevision>().AsNoTracking()
            .Where(r => ids.Contains(r.PocId) && r.RunId != null)
            .Select(r => new DeliveryPocRunLink(r.PocId, r.RunId!, r.Actor, null)).ToListAsync(ct);
        return [.. audited, .. revisions];
    }

    public async Task<IReadOnlyList<DeliveryPocConversation>> ConversationsAsync(IReadOnlyCollection<long> pocIds, CancellationToken ct)
    {
        if (pocIds.Count == 0) return [];
        long[] ids = [.. pocIds];
        return await unitOfWork.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.PocId != null && ids.Contains(s.PocId.Value))
            .Select(s => new DeliveryPocConversation(s.PocId!.Value, s.TranscriptJson)).ToListAsync(ct);
    }
}
