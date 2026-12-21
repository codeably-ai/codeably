using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534j: who holds a preview's place on a target, both ways — a PoC whose address or key a preview host or
/// namespace takes (moved here from PocPreviewRepository, 2026-12-07-77d3e), a ticket branch preview whose key a PoC's or
/// another preview's takes — and a ticket's branch preview row.
/// </summary>
public sealed class PreviewPlaceRepository(IUnitOfWork unitOfWork)
{
    /// <summary>The key of another live PoC on <paramref name="target"/> whose address is <paramref name="address"/> or whose
    /// key is <paramref name="key"/>, or null.</summary>
    public Task<string?> HolderAsync(string target, string address, string key, long self, CancellationToken ct) =>
        unitOfWork.Set<Poc>().AsNoTracking()
            .Where(p => p.Id != self && p.Target == target && ((p.LiveName != null && p.Address == address) || p.Name == key))
            .Select(p => p.Name).FirstOrDefaultAsync(ct);

    /// <summary>Who else's preview on <paramref name="target"/> takes the namespace of <paramref name="name"/> or the host of
    /// <paramref name="address"/> — a PoC's preview is named after its key and its address, a branch preview after its key
    /// alone — named; the preview <paramref name="self"/> and its own PoC do not count.</summary>
    public async Task<string?> KeyHolderAsync(string target, string name, string address, PreviewId self, CancellationToken ct)
    {
        var ownPoc = await unitOfWork.Set<Preview>().AsNoTracking().Where(p => p.Id == self.Value).Select(p => p.PocId).FirstOrDefaultAsync(ct);
        var poc = await unitOfWork.Set<Poc>().AsNoTracking()
            .Where(p => p.Id != ownPoc && p.Target == target && ((p.LiveName != null && p.Address == address) || p.Name == name))
            .Select(p => p.Name).FirstOrDefaultAsync(ct);
        if (poc is not null) return $"the PoC '{poc}'";
        var ticket = await unitOfWork.Set<Preview>().AsNoTracking()
            .Where(p => p.Kind == PreviewKinds.Branch && p.Id != self.Value && p.Target == target && (p.Key == name || p.Key == address))
            .Select(p => p.Project + "/" + p.Ticket).FirstOrDefaultAsync(ct);
        return ticket is null ? null : $"the preview of ticket {ticket}";
    }

    /// <summary>The ticket ('&lt;project&gt;/&lt;ticket&gt;') whose branch preview on <paramref name="target"/> has the key
    /// <paramref name="key"/>, or null — what a new PoC address may not take.</summary>
    public Task<string?> BranchHolderAsync(string target, string key, CancellationToken ct) =>
        unitOfWork.Set<Preview>().AsNoTracking().Where(p => p.Kind == PreviewKinds.Branch && p.Target == target && p.Key == key)
            .Select(p => p.Project + "/" + p.Ticket).FirstOrDefaultAsync(ct);

    /// <summary>A ticket's branch preview row, untracked; null before its first wake.</summary>
    public Task<Preview?> BranchAsync(string project, string ticket, CancellationToken ct) =>
        unitOfWork.Set<Preview>().AsNoTracking().FirstOrDefaultAsync(p => p.Kind == PreviewKinds.Branch && p.Project == project && p.Ticket == ticket, ct);

    /// <summary>2026-12-21-5fc2: the ticket branch previews of <paramref name="project"/>.</summary>
    public async Task<IReadOnlyList<BranchPreview>> BranchesAsync(string project, CancellationToken ct) =>
        await unitOfWork.Set<Preview>().AsNoTracking().Where(p => p.Kind == PreviewKinds.Branch && p.Project == project)
            .OrderBy(p => p.Id)
            .Select(p => new BranchPreview(new PreviewId(p.Id), p.Ticket!, p.Branch!, p.Repo!, p.Key!, p.Target!))
            .ToListAsync(ct);

    /// <summary>A branch preview row by its id, untracked.</summary>
    public Task<Preview?> BranchAsync(PreviewId id, CancellationToken ct) =>
        unitOfWork.Set<Preview>().AsNoTracking().FirstOrDefaultAsync(p => p.Kind == PreviewKinds.Branch && p.Id == id.Value, ct);
}
