using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Services.SpecDialog;

namespace AgentSmith.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: ListTasks — the caller's open conversations an agent leads, read from the conversation list at its
/// ceiling and each one's view. A conversation a person leads or nobody has led yet is not listed: its first A2A message
/// would claim it and lock the person out. Newest activity first, paged by an opaque cursor; totalSize counts what the
/// filters left.
/// </summary>
internal sealed class A2aListTasks(A2aConversationTasks tasks, TalkRoutes routes) : IA2aMethod
{
    public string Name => "ListTasks";

    public async Task<object> InvokeAsync(A2aCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        var request = A2aListRequest.Read(call.Params);
        var ordered = (await ListedAsync(request, call.Authorization, ct))
            .OrderByDescending(t => t.At).ThenByDescending(t => t.Session, StringComparer.Ordinal).ToList();
        var rest = ordered.Where(t => request.After?.Precedes(t.At, t.Session) ?? true).ToList();
        var page = rest.Take(request.PageSize).ToList();
        var result = new List<A2aTask>();
        foreach (var (id, view, _, _) in page)
            result.Add(await tasks.TaskAsync(id, view, null, request.HistoryLength, request.IncludeArtifacts, call.Authorization, ct));
        var next = rest.Count > page.Count ? new A2aListCursor(page[^1].At, page[^1].Session).Encode() : string.Empty;
        return new A2aTaskList(result, next, request.PageSize, ordered.Count);
    }

    // Every open conversation an agent leads that the filters keep; statusTimestampAfter keeps a task updated at it.
    private async Task<List<(string Id, TalkView View, DateTimeOffset At, string Session)>> ListedAsync(
        A2aListRequest request, string? authorization, CancellationToken ct)
    {
        var listed = new List<(string Id, TalkView View, DateTimeOffset At, string Session)>();
        foreach (var (id, at, session) in await OpenAsync(request.ContextId, authorization, ct))
        {
            var view = await ReadAsync(id, authorization, ct);
            if (view is not { Open: true, LedBy: DialogWriterClaims.Agent }) continue;
            if (request.Status is { } status && A2aTaskState.Of(view, null) != status) continue;
            var (moved, sessionId) = (view.LastActivityAt ?? at, view.SessionId ?? session);
            if (request.StatusAfter is { } after && moved < after) continue;
            listed.Add((id, view, moved, sessionId));
        }
        return listed;
    }

    // The caller's open conversations from the list route (the ceiling's most recently created), the dialog id each is on.
    private async Task<IReadOnlyList<(string Id, DateTimeOffset At, string Session)>> OpenAsync(
        string? contextId, string? authorization, CancellationToken ct)
    {
        Mcp.McpRouteAnswer answer;
        try
        {
            answer = await routes.SendAsync(A2aBindings.Conversations, authorization, ct);
        }
        catch (TalkRouteRefusedException refused)
        {
            throw A2aRefusals.Of(refused, contextId ?? string.Empty);
        }
        return Rows(answer.Body, contextId);
    }

    private static IReadOnlyList<(string Id, DateTimeOffset At, string Session)> Rows(string body, string? contextId) =>
    [
        .. ((JsonNode.Parse(body) as JsonObject)?["conversations"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(row => (Id: Text(row, "openDialogId"), At: row["lastActivityAt"]?.GetValue<DateTimeOffset>(), Session: Text(row, "sessionId")))
            .Where(row => row.Id is not null && row.Session is not null && (contextId is null || row.Id == contextId))
            .Select(row => (row.Id!, row.At ?? DateTimeOffset.MinValue, row.Session!)),
    ];

    // A conversation whose view is refused or unreadable now is left out of the page, not an error of the list.
    private async Task<TalkView?> ReadAsync(string id, string? authorization, CancellationToken ct)
    {
        try
        {
            return await routes.ReadAsync(id, authorization, ct);
        }
        catch (Exception unread) when (unread is HttpRequestException or JsonException or TalkRouteRefusedException)
        {
            return null;
        }
    }

    private static string? Text(JsonObject row, string name) =>
        row[name] is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;
}
