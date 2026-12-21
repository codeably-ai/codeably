namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: the rows a query answered, in its columns' order; <see cref="HasMore"/> when the source holds
/// more rows past the limit.</summary>
public sealed record DataRows(IReadOnlyList<string> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows, bool HasMore);
