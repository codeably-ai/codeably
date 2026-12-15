using System.Text.Json.Nodes;

namespace AgentSmith.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: reads the spec-dialog view route's JSON (GET /api/spec-dialog/{dialogId}) into a
/// <see cref="TalkView"/>. A question of kind approval is the awaiting draft's card, its question id the proposal id;
/// any other question is one the turn is blocked on.
/// </summary>
internal sealed class TalkViewReader
{
    private const string ApprovalKind = "approval";

    public TalkView Read(string json)
    {
        var view = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidOperationException("The view route answered no object.");
        var session = view["session"] as JsonObject;
        var question = view["question"] as JsonObject;
        var approval = Text(question, "kind") == ApprovalKind;
        return new TalkView(
            session is not null,
            [.. Items(session?["transcript"]).Select(t => new TalkTurn(
                Text(t, "role") == "assistant", Text(t, "text") ?? "", t["frameworkLine"]?.GetValue<bool>() == true))],
            view["turn"]?["computing"]?.GetValue<bool>() == true,
            question is not null && !approval ? Text(question, "text") : null,
            question is not null && !approval ? Text(question, "questionId") : null,
            approval ? Text(question, "questionId") : null,
            approval ? [.. Items(session?["proposal"]?["questions"]).Select(q => Text(q, "question")).OfType<string>()] : [],
            [.. Items(view["projects"]).Select(p => Text(p, "name")).OfType<string>()],
            Text(session, "ledBy"),
            [.. Items(view["turn"]?["steps"]).Select(Step)],
            view["turn"]?["elapsedSeconds"] is JsonValue elapsed && elapsed.TryGetValue<int>(out var seconds) ? seconds : 0,
            Text(session, "sessionId"), // 2026-12-15-4d80a
            session?["lastActivityAt"] is JsonValue at && at.TryGetValue<DateTimeOffset>(out var active) ? active : null);
    }

    private static Models.TurnStep Step(JsonObject step) => new(
        Text(step, "kind") ?? string.Empty, Text(step, "name"), Text(step, "detail"),
        step["seq"] is JsonValue seq && seq.TryGetValue<int>(out var at) ? at : 0);

    private static IEnumerable<JsonObject> Items(JsonNode? array) =>
        array is JsonArray items ? items.OfType<JsonObject>() : [];

    private static string? Text(JsonNode? node, string name) =>
        node?[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
