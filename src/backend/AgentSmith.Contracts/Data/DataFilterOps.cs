namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: the operators a <see cref="DataFilter"/> may use — a closed list.</summary>
public static class DataFilterOps
{
    public const string In = "in";
    public const string Like = "like";
    public const string IsNull = "is_null";

    public static IReadOnlyList<string> Comparisons { get; } = ["=", "<>", "<", "<=", ">", ">="];

    public static IReadOnlyList<string> All { get; } = [.. Comparisons, In, Like, IsNull];

    public static bool IsKnown(string? op) => op is not null && All.Contains(op.Trim().ToLowerInvariant(), StringComparer.Ordinal);
}
