using AgentSmith.Contracts.Pocs;

namespace AgentSmith.Application.Services.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e: whether a PoC's privacy confirmation still covers what it discloses. A confirmation covers what was
/// disclosed: a person added since, a connection added since, or a connection whose slice or masked columns changed asks
/// again; someone removed does not. Without a technical connection nothing needs confirming.
/// </summary>
public static class PocPrivacyStaleness
{
    public static string? WhyNot(PocAudience audience, IReadOnlyList<PocConnectionFrame> frames)
    {
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(frames);
        if (frames.Count == 0) return null;
        if (audience.Confirmed is not { } confirmed)
            return $"'{audience.Title}' shows data from {Names(frames.Select(f => f.Name))}, and nobody has confirmed its privacy "
                + "notice. A maker confirms it under People.";
        var added = audience.Members.Where(m => !confirmed.Audience.Contains(m.Key, StringComparer.Ordinal)).Select(m => m.Name).ToList();
        var changed = frames.Where(f => !confirmed.Connections.TryGetValue(f.Name, out var print) || print != PocPrivacyFingerprint.Of(f))
            .Select(f => f.Name).ToList();
        if (added.Count == 0 && changed.Count == 0) return null;
        var what = new List<string>();
        if (added.Count > 0) what.Add($"{Names(added)} joined its audience");
        if (changed.Count > 0) what.Add($"{Names(changed)} now disclose{(changed.Count == 1 ? "s" : string.Empty)} other data");
        return $"'{audience.Title}''s privacy notice was confirmed for less than it discloses now: {string.Join("; ", what)}. "
            + "A maker confirms it again under People.";
    }

    private static string Names(IEnumerable<string> names) => string.Join(", ", names.Select(n => $"'{n}'"));
}
