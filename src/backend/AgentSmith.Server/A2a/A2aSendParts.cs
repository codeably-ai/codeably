using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a message's parts as one conversation message — the text parts joined, or one data part
/// {"decide": {"proposalId", "decision": "approve" | "reject"}} deciding an offered draft, never both. A file (raw or
/// url) is a content type this agent does not take.
/// </summary>
internal static class A2aSendParts
{
    private const string DecideShape = "{\"decide\": {\"proposalId\": \"…\", \"decision\": \"approve\" or \"reject\"}}";

    public static (string? Text, TalkDecision? Decide) Read(JsonNode? parts)
    {
        if (parts is not JsonArray list || list.Count == 0) throw A2aErrors.Params("message.parts holds at least one part.");
        var read = list.Select(Part).ToList();
        var texts = read.Select(p => p.Text).OfType<string>().ToList();
        var decisions = read.Select(p => p.Decide).OfType<TalkDecision>().ToList();
        if (decisions.Count > 1) throw A2aErrors.Params("A message decides one draft.");
        if (decisions.Count == 1 && texts.Count > 0) throw A2aErrors.Params("A message says something or decides a draft, not both.");
        if (decisions.Count == 0 && texts.Count == 0) throw A2aErrors.Params("message.parts holds no text.");
        return (decisions.Count == 0 ? string.Join("\n\n", texts) : null, decisions.SingleOrDefault());
    }

    // One part: its text (an empty one says nothing), its decision, or the refusal of what it carries.
    private static (string? Text, TalkDecision? Decide) Part(JsonNode? part)
    {
        if (part is not JsonObject given) throw A2aErrors.Params("Each of message.parts is an object.");
        if (given.ContainsKey("raw")) throw A2aErrors.ContentType("raw (file)");
        if (given.ContainsKey("url")) throw A2aErrors.ContentType("url (file)");
        if (given.ContainsKey("data")) return (null, Decision(given["data"]));
        if (!given.ContainsKey("text")) throw A2aErrors.Params("A part holds text, raw, url or data.");
        return (A2aParams.Text(given, "text", "a part's text"), null);
    }

    private static TalkDecision Decision(JsonNode? data)
    {
        var decide = (data as JsonObject)?["decide"] as JsonObject;
        var proposal = decide?["proposalId"] is JsonValue id && id.GetValueKind() == JsonValueKind.String ? id.GetValue<string>() : null;
        var word = decide?["decision"] is JsonValue w && w.GetValueKind() == JsonValueKind.String ? w.GetValue<string>() : null;
        if (string.IsNullOrWhiteSpace(proposal) || word is not ("approve" or "reject"))
            throw A2aErrors.Params($"A data part decides an offered draft: {DecideShape}.");
        return new TalkDecision(proposal, word == "approve");
    }
}
