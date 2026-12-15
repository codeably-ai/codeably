using System.Text.Json;
using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: typed reads of a method's params; a value of the wrong type is -32602 naming the field.</summary>
internal static class A2aParams
{
    public static string? Text(JsonObject? node, string name, string field) => node?[name] switch
    {
        null => null,
        JsonValue value when value.GetValueKind() == JsonValueKind.String => NonEmpty(value.GetValue<string>()),
        _ => throw A2aErrors.Params($"{field} is a string."),
    };

    public static string RequiredText(JsonObject node, string name) =>
        Text(node, name, name) ?? throw A2aErrors.Params($"{name} is required.");

    public static int? Count(JsonObject? node, string name, string field) => node?[name] switch
    {
        null => null,
        JsonValue value when value.GetValueKind() == JsonValueKind.Number && value.TryGetValue<int>(out var count) && count >= 0 => count,
        _ => throw A2aErrors.Params($"{field} is a whole number of at least 0."),
    };

    public static bool Flag(JsonObject? node, string name, string field) => node?[name] switch
    {
        null => false,
        JsonValue value when value.GetValueKind() is JsonValueKind.True or JsonValueKind.False => value.GetValue<bool>(),
        _ => throw A2aErrors.Params($"{field} is true or false."),
    };

    public static JsonObject? Object(JsonObject? node, string name, string field) => node?[name] switch
    {
        null => null,
        JsonObject found => found,
        _ => throw A2aErrors.Params($"{field} is an object."),
    };

    private static string? NonEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
