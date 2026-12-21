namespace AgentSmith.Contracts.Models.ConfigStudio;

/// <summary>
/// 2026-12-20-7534c: one table of a database connection's slice — the only table names and columns the data layer lets a
/// query touch, and of those the columns <see cref="Masked"/> for every model-bound read (an agent sees "***" and may not
/// filter or order on them). An app read, which no model sees, gets their values.
/// </summary>
public sealed record ConnectionSliceTable(string Name, IReadOnlyList<string> Columns, IReadOnlyList<string>? Masked = null)
{
    public ConnectionSliceTable() : this(string.Empty, []) { }

    /// <summary>Whether <paramref name="column"/> is one of this table's slice columns, compared as the slice spells it.</summary>
    public string? Column(string? column) =>
        Columns.FirstOrDefault(c => string.Equals(c, column?.Trim(), StringComparison.OrdinalIgnoreCase));

    public bool IsMasked(string column) =>
        (Masked ?? []).Any(m => string.Equals(m, column, StringComparison.OrdinalIgnoreCase));
}
