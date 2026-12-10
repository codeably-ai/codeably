using System.Text.Json;

namespace AgentSmith.Application.Services.Pocs.Preview;

/// <summary>
/// 2026-12-10-0bcea: reads the dev server's answer to <see cref="PocPreviewSync.StatusPath"/> —
/// <c>{"state": "building" | "ready" | "failed", "revision": …, "error": …}</c>. An answer that is not that JSON has no state.
/// </summary>
public static class PocPreviewSyncStatus
{
    public const string Ready = "ready";
    public const string Failed = "failed";

    public static string? StateOf(string said) => Field(said, "state");

    /// <summary>The build's error, or the whole answer when it names none.</summary>
    public static string ErrorOf(string said) => Field(said, "error") ?? said;

    private static string? Field(string said, string name)
    {
        try
        {
            using var json = JsonDocument.Parse(said);
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty(name, out var value)
                && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
