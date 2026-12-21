using System.Text.Json;

namespace AgentSmith.Contracts.Data;

/// <summary>2026-12-20-7534c: one condition of a <see cref="DataQuery"/> — a slice column, an operator of
/// <see cref="DataFilterOps"/> and its value (an array for <c>in</c>; for <c>is_null</c> absent or true, or false for
/// "is not null"). The value is always bound as a parameter, never written into the statement.</summary>
public sealed record DataFilter(string Column, string Op, JsonElement? Value = null);
