using System.Text.Json.Nodes;

namespace AgentSmith.Server.A2a;

/// <summary>2026-12-15-4d80a: A2A's Part — a flattened oneof (text, raw, url or data) with its optional metadata,
/// filename and media type.</summary>
internal sealed record A2aPart(
    string? Text = null, JsonNode? Data = null, string? Url = null, string? Raw = null, JsonObject? Metadata = null,
    string? Filename = null, string? MediaType = null)
{
    public static A2aPart OfText(string text) => new(Text: text);

    public static A2aPart OfData(JsonNode data) => new(Data: data);
}

/// <summary>2026-12-15-4d80a: A2A's Message — one turn of a conversation, the caller's (ROLE_USER) or codeably's
/// (ROLE_AGENT).</summary>
internal sealed record A2aMessage(
    string MessageId, string Role, IReadOnlyList<A2aPart> Parts, string? ContextId = null, string? TaskId = null,
    JsonObject? Metadata = null);
