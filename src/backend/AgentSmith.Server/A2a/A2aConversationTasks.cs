using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Server.Mcp.Talk;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: a conversation read as a task over the server's own routes with the caller's credential — the
/// view (GET /api/spec-dialog/{dialogId}) for its state, the filed work (…/filed-work) for its artifacts, one per filed
/// ticket. A caller without runs.read is refused the filed work (403, or the project scope's empty 404); the task then
/// carries no artifacts.
/// </summary>
internal sealed class A2aConversationTasks(TalkRoutes routes, A2aTaskComposer composer)
{
    /// <summary>The conversation's view; a refused read is the A2A error it means.</summary>
    public async Task<TalkView> ViewAsync(string id, string? authorization, CancellationToken ct)
    {
        try
        {
            return await routes.ReadAsync(id, authorization, ct);
        }
        catch (TalkRouteRefusedException refused)
        {
            throw A2aRefusals.Of(refused, id);
        }
    }

    /// <summary>The view of an open conversation; none open on the id is TaskNotFound.</summary>
    public async Task<TalkView> OpenViewAsync(string id, string? authorization, CancellationToken ct) =>
        await ViewAsync(id, authorization, ct) is { Open: true } view ? view : throw A2aErrors.NotFound(id);

    public async Task<A2aTask> TaskAsync(
        string id, TalkView view, TalkMark? sent, int? historyLength, bool withArtifacts, string? authorization,
        CancellationToken ct, string? statusText = null)
    {
        var artifacts = withArtifacts && view.Open ? await ArtifactsAsync(id, authorization, ct) : null;
        return composer.Of(id, view, sent, historyLength, artifacts, statusText);
    }

    /// <summary>One artifact per filed ticket, named by its reference, the row as a data part; null when refused.</summary>
    public async Task<IReadOnlyList<A2aArtifact>?> ArtifactsAsync(string id, string? authorization, CancellationToken ct)
    {
        Mcp.McpRouteAnswer answer;
        try
        {
            answer = await routes.SendAsync(A2aBindings.FiledWork, authorization, ct, (TalkBindings.Conversation, id));
        }
        catch (TalkRouteRefusedException refused)
            when (refused.Answer.Status is StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound)
        {
            return null;
        }
        return Artifacts(id, answer.Body);
    }

    private static IReadOnlyList<A2aArtifact> Artifacts(string id, string body) =>
    [
        .. ((JsonNode.Parse(body) as JsonObject)?["tickets"] as JsonArray ?? []).OfType<JsonObject>().Select((row, index) =>
        {
            var reference = row["reference"] is JsonValue value && value.GetValueKind() == JsonValueKind.String
                ? value.GetValue<string>() : $"{id}:ticket:{index}";
            return new A2aArtifact(reference, [A2aPart.OfData(row.DeepClone())], reference);
        }),
    ];
}
