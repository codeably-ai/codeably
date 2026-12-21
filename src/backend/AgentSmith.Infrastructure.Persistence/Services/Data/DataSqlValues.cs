using System.Text.Json;

namespace AgentSmith.Infrastructure.Persistence.Services.Data;

/// <summary>2026-12-20-7534c: a filter's JSON value as the value a parameter binds — a string, a whole or decimal number, a
/// boolean or null; an array for <c>in</c>. An object is no value a column holds and is refused.</summary>
public sealed class DataSqlValues
{
    public object? One(JsonElement? value) => value is not { } v ? null : v.ValueKind switch
    {
        JsonValueKind.String => v.GetString(),
        JsonValueKind.Number => v.TryGetInt64(out var whole) ? whole : v.TryGetDecimal(out var exact) ? exact : v.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => throw new InvalidOperationException($"A filter value is a {v.ValueKind}; a column holds a string, a number, a boolean or null."),
    };

    public IReadOnlyList<object?> Many(JsonElement? value) => value is { ValueKind: JsonValueKind.Array } array
        ? [.. array.EnumerateArray().Select(e => One(e))]
        : [One(value)];

    /// <summary>Whether an is_null filter's value asks for "is not null".</summary>
    public bool IsFalse(JsonElement? value) => value is { ValueKind: JsonValueKind.False };
}
