using System.Text.Json.Nodes;
using AgentSmith.Server.A2a;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80b: a stream read back — its data: envelopes and keepalive comments, and an event's state and
/// text as a case asserts them.</summary>
internal static class A2aStreamFrames
{
    public static IReadOnlyList<JsonObject> Data(string body) =>
    [
        .. body.Split("\n\n", StringSplitOptions.RemoveEmptyEntries)
            .Where(frame => frame.StartsWith("data: ", StringComparison.Ordinal))
            .Select(frame => JsonNode.Parse(frame["data: ".Length..])!.AsObject()),
    ];

    public static int Keepalives(string body) =>
        body.Split("\n\n", StringSplitOptions.RemoveEmptyEntries).Count(frame => frame == ": keepalive");

    /// <summary>"STATE: text" of a task or statusUpdate envelope, "error CODE" of an error one.</summary>
    public static string Said(JsonObject envelope)
    {
        if (envelope["error"] is { } error) return $"error {error["code"]}";
        var result = envelope["result"]!;
        var status = (result["task"] ?? result["statusUpdate"])!["status"]!;
        var texts = status["message"]?["parts"]?.AsArray().Select(p => p?["text"]?.GetValue<string>()).OfType<string>() ?? [];
        return $"{status["state"]!.GetValue<string>()["TASK_STATE_".Length..]}: {string.Join(" | ", texts)}".TrimEnd(' ', ':');
    }

    /// <summary>The same for an event the stream yields, before it is framed.</summary>
    public static string Said(A2aStreamEvent item) =>
        item.IsKeepalive ? "keepalive" : Said(JsonNode.Parse(A2aEventStreamResult.Frame(1, item)["data: ".Length..])!.AsObject());
}
