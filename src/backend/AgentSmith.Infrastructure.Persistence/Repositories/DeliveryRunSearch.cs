using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-14-666cf: the delivery page's search, in the query and so before the ceiling — a run whose id, ticket id,
/// ticket title or one of its repositories holds the text, case ignored on every provider. Blank searches nothing.
/// The PoC runs pass whole when their PoC's title or name matched (<c>passing</c>), else they are searched as runs.
/// </summary>
public static class DeliveryRunSearch
{
    public static IQueryable<Run> Matching(
        this IQueryable<Run> runs, IQueryable<RunRepo> repos, string? search, IReadOnlyCollection<string>? passing = null)
    {
        if (string.IsNullOrWhiteSpace(search)) return runs;
        var term = search.Trim().ToLower();
        string[] whole = [.. passing ?? []];
        return runs.Where(r => whole.Contains(r.Id) || r.Id.ToLower().Contains(term) || r.TicketId.ToLower().Contains(term)
                               || (r.TicketTitle != null && r.TicketTitle.ToLower().Contains(term))
                               || repos.Any(p => p.RunId == r.Id && p.RepoName.ToLower().Contains(term)));
    }
}
