namespace AgentSmith.Server.Models;

/// <summary>
/// 2026-12-14-666cf: what the Delivery page is filtered by, as GET /api/delivery took it and echoes it back. An empty
/// list selects nothing and so lets everything through. Kind, project and search narrow the runs read; outcome and
/// started-by filter the runs read. From and To (UTC dates, To inclusive) replace the period when given.
/// </summary>
public sealed record DeliveryFilter(
    string? Q,
    IReadOnlyList<string> Kinds,
    IReadOnlyList<string> Outcomes,
    IReadOnlyList<string> Projects,
    IReadOnlyList<string> StartedBy,
    DateOnly? From,
    DateOnly? To)
{
    /// <summary>Nothing filtered.</summary>
    public static DeliveryFilter None { get; } = new(null, [], [], [], [], null, null);

    public bool Wants(string kind) => Kinds.Count == 0 || Kinds.Contains(kind, StringComparer.Ordinal);
}
