using AgentSmith.Contracts.Models;

namespace AgentSmith.Application.Services;

/// <summary>
/// 2026-12-10-0e50a: the Nuclei findings as the scan master reads them — one line per template that
/// matched, with its severity, name, how often and where it matched first, and its tags. The master
/// read only a count per severity before, so it could not tell an exposed .git/config from a
/// technology banner, and could not look at either.
/// </summary>
internal static class NucleiTemplateLines
{
    internal static IEnumerable<string> Of(IReadOnlyList<NucleiFinding> findings, Func<string, int> severityOrder) =>
        findings
            .GroupBy(f => f.TemplateId, StringComparer.Ordinal)
            .OrderByDescending(g => severityOrder(g.First().Severity))
            .ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(Line);

    private static string Line(IGrouping<string, NucleiFinding> template)
    {
        var first = template.First();
        var where = template.Count() == 1
            ? first.MatchedUrl
            : $"{template.Count()} matches, first {first.MatchedUrl}";
        var tags = first.Tags is { Count: > 0 } t ? $" (tags: {string.Join(", ", t)})" : string.Empty;
        return $"- [{first.Severity.ToUpperInvariant()}] {template.Key}: {first.Name} — {where}{tags}";
    }
}
