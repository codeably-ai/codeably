using AgentSmith.Infrastructure.Persistence.Entities;

namespace AgentSmith.Server.Services.Delivery;

/// <summary>
/// 2026-12-14-666cf: the PoCs the caller may see and the runs their records name — what the PoC rows are read from.
/// A run id begins with its instant, so the window's runs are found by text range before any query.
/// </summary>
public sealed record DeliveryPocMap(IReadOnlyDictionary<long, Poc> Pocs, IReadOnlyDictionary<string, DeliveryPocRun> Runs)
{
    /// <summary>What a PoC row's key starts with in place of a ticket id.</summary>
    public const string KeyPrefix = "poc:";

    public static DeliveryPocMap Empty { get; } = new(new Dictionary<long, Poc>(), new Dictionary<string, DeliveryPocRun>());

    public IReadOnlyList<string> RunIdsIn(string fromId, string toId) =>
        [.. Runs.Keys.Where(id => string.CompareOrdinal(id, fromId) >= 0 && string.CompareOrdinal(id, toId) < 0)];

    /// <summary>The runs of the PoCs whose title or name holds the search; none for a blank search.</summary>
    public IReadOnlyList<string> PassingRunIds(string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return [];
        var term = search.Trim();
        var matched = Pocs.Values
            .Where(p => p.Title.Contains(term, StringComparison.OrdinalIgnoreCase) || p.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Id).ToHashSet();
        return [.. Runs.Where(r => matched.Contains(r.Value.PocId)).Select(r => r.Key)];
    }

    /// <summary>The PoC row's key in place of a ticket id.</summary>
    public static string KeyOf(long pocId) => KeyPrefix + pocId;
}
