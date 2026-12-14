using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cb: what the Sketches page lists — the conversations that hold a sketch page (<see cref="MockRows"/>),
/// and their pages without bytes. Work it out's are one owner's (origin person or series) within a project scope; the PoC
/// conversations are all of them, for the caller's reach to narrow.
/// </summary>
public sealed class SketchLibraryReadRepository(IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<SpecDialogSession>> WorkItOutSessionsAsync(
        string platform, string owner, ProjectScope scope, CancellationToken ct) =>
        await Holding(platform).Where(s => s.Origin != SpecDialogOrigin.Poc && s.UserId == owner).Within(scope).ToListAsync(ct);

    public async Task<IReadOnlyList<SpecDialogSession>> PocSessionsAsync(string platform, CancellationToken ct) =>
        await Holding(platform).Where(s => s.Origin == SpecDialogOrigin.Poc).ToListAsync(ct);

    public async Task<IReadOnlyList<SketchPageRow>> PagesAsync(IReadOnlyCollection<string> sessionIds, CancellationToken ct)
    {
        var ids = sessionIds.ToList();
        var shots = Mocks().Where(f => ids.Contains(f.SessionId) && f.MediaType == MockRows.ShotType);
        var rows = await Mocks().Where(f => ids.Contains(f.SessionId) && f.MediaType == MockRows.PageType)
            .Select(f => new { f.SessionId, f.SetId, f.RelativePath, f.Id, f.CreatedAt, HasShot = shots.Any(s => s.SetId == f.SetId) })
            .ToListAsync(ct);
        return [.. rows.Select(r => new SketchPageRow(r.SessionId, r.SetId, MockRows.SpecOf(r.RelativePath), r.Id, r.CreatedAt, r.HasShot))];
    }

    private IQueryable<SpecDialogSession> Holding(string platform)
    {
        var held = Mocks().Where(f => f.MediaType == MockRows.PageType).Select(f => f.SessionId);
        return unitOfWork.Set<SpecDialogSession>().AsNoTracking().Where(s => s.Platform == platform && held.Contains(s.SessionId));
    }

    private IQueryable<ReferenceFile> Mocks() =>
        unitOfWork.Set<ReferenceFile>().AsNoTracking().Where(f => f.Kind == ReferenceFileKind.Mock);
}
