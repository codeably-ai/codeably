using System.Text.Json;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: reads talk's arguments. A first call names a project and a message; a later call names the
/// conversation and a message, a decision, or nothing (it collects the reply of a turn still running). Anything else is
/// refused naming what the call should have passed, so nothing the caller sent is silently dropped.
/// </summary>
internal sealed class TalkRequestReader
{
    internal static readonly string[] Names = ["message", "project", "conversation", "decide", TalkBindings.Since];

    public (TalkRequest? Request, string? Refusal) Read(IReadOnlyDictionary<string, JsonElement> arguments)
    {
        var given = arguments.Where(a => a.Value.ValueKind != JsonValueKind.Null).ToDictionary(a => a.Key, a => a.Value);
        if (given.Keys.Except(Names).ToList() is { Count: > 0 } unknown)
            return Refused($"talk takes no {string.Join(", ", unknown)}; it takes {string.Join(", ", Names)}.");
        if (given.FirstOrDefault(a => a.Key is not ("decide" or TalkBindings.Since) && !IsText(a.Value)) is { Key: { } wrong })
            return Refused($"talk takes {wrong} as a non-empty string.");
        if (given.TryGetValue(TalkBindings.Since, out var since) && !(since.TryGetInt32(out var seq) && seq >= 0))
            return Refused("talk takes since as the whole number a still-running answer gave.");
        var (decide, refusal) = Decision(given);
        if (refusal is not null) return Refused(refusal);
        var request = new TalkRequest(TextOf(given, "message"), TextOf(given, "project"), TextOf(given, "conversation"), decide,
            given.TryGetValue(TalkBindings.Since, out var cursor) ? cursor.GetInt32() : null);
        return Shape(request) is { } wrongShape ? Refused(wrongShape) : (request, null);
    }

    private static string? Shape(TalkRequest request) => request switch
    {
        { Message: not null, Decide: not null } => "talk takes a message or a decide, not both in one call.",
        { Conversation: null, Decide: not null } => "decide needs the conversation the draft was offered in.",
        { Conversation: null } when request.Project is null || request.Message is null =>
            "A first talk names a project and a message; a later one names the conversation talk answered with.",
        { Conversation: null, Since: not null } => "since names a step of a conversation's running turn; pass the conversation too.",
        { Conversation: not null, Project: not null } => "project opens a conversation; a later talk names the conversation alone.",
        _ => null,
    };

    private static (TalkDecision?, string?) Decision(IReadOnlyDictionary<string, JsonElement> given)
    {
        if (!given.TryGetValue("decide", out var decide)) return (null, null);
        const string expected = "decide takes {\"proposal_id\": the id talk answered with, \"decision\": \"approve\" or \"reject\"}.";
        if (decide.ValueKind != JsonValueKind.Object
            || !decide.TryGetProperty("proposal_id", out var id) || !IsText(id)
            || !decide.TryGetProperty("decision", out var word) || !IsText(word) || word.GetString() is not ("approve" or "reject"))
            return (null, expected);
        return (new TalkDecision(id.GetString()!, word.GetString() == "approve"), null);
    }

    private static bool IsText(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(value.GetString());

    private static string? TextOf(IReadOnlyDictionary<string, JsonElement> given, string name) =>
        given.TryGetValue(name, out var value) ? value.GetString()!.Trim() : null;

    private static (TalkRequest?, string?) Refused(string reason) => (null, reason);
}
