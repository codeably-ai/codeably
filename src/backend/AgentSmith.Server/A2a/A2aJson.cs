using System.Text.Json;
using System.Text.Json.Serialization;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: A2A's ProtoJSON as this host writes it — camelCase field names, an unset field left out rather than
/// written as null. Enum values are written as their proto names by the records themselves (<see cref="A2aTaskStates"/>).
/// </summary>
internal static class A2aJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>A timestamp as A2A writes one: UTC, ISO 8601, with a Z.</summary>
    public static string Timestamp(DateTimeOffset at) =>
        at.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", System.Globalization.CultureInfo.InvariantCulture);
}
