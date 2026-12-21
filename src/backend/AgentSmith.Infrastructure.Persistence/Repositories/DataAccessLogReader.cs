using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-20-7534f: one page of the access log, newest first by id (the order entries were written in), after the cursor
/// id when one is given. <see cref="DataAccessLogFilter.Pocs"/>, when set, keeps only entries of those PoCs — a maker's.
/// </summary>
public sealed class DataAccessLogReader(IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<DataAccessEntry>> PageAsync(DataAccessLogFilter filter, int take, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return await Filtered(unitOfWork.Set<DataAccessEntry>().AsNoTracking(), filter)
            .OrderByDescending(e => e.Id).Take(take).ToListAsync(ct);
    }

    private static IQueryable<DataAccessEntry> Filtered(IQueryable<DataAccessEntry> rows, DataAccessLogFilter f)
    {
        if (f.Pocs is { } pocs) rows = rows.Where(e => e.PocId != null && pocs.Contains(e.PocId.Value));
        if (f.Connection is { } connection) rows = rows.Where(e => e.Connection == connection);
        if (f.Person is { } person) rows = rows.Where(e => e.Principal == person || e.PersonName == person);
        if (f.PocId is { } poc) rows = rows.Where(e => e.PocId == poc);
        if (f.Project is { } project) rows = rows.Where(e => e.Project == project);
        if (f.RunId is { } run) rows = rows.Where(e => e.RunId == run);
        if (f.Outcome is { } outcome) rows = rows.Where(e => e.Outcome == outcome);
        if (f.FromTicks is { } from) rows = rows.Where(e => e.AtTicks >= from);
        if (f.ToTicks is { } to) rows = rows.Where(e => e.AtTicks < to);
        if (f.BeforeId is { } before) rows = rows.Where(e => e.Id < before);
        return rows;
    }
}
