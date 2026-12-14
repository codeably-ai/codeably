using System.Text.Json.Serialization;

namespace AgentSmith.Application.Services.Secrets;

/// <summary>2026-12-14-666ce: one known secret format of Resources/SecretShapes/secret-shapes.json — what a message is
/// refused for. <see cref="ValueGroup"/> is the group holding the value (0: the whole match); the composer replaces that
/// span with ${<see cref="SuggestedName"/>} once the value is stored. Examples and near misses prove the pattern.</summary>
public sealed record SecretShape(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("pattern")] string Pattern,
    [property: JsonPropertyName("ignore_case")] bool IgnoreCase,
    [property: JsonPropertyName("suggested_name")] string SuggestedName,
    [property: JsonPropertyName("value_group")] int ValueGroup,
    [property: JsonPropertyName("examples")] IReadOnlyList<string> Examples,
    [property: JsonPropertyName("near_misses")] IReadOnlyList<string> NearMisses);
