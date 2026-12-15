using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AgentSmith.Tests.Server.Mcp.Talk;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: the conversation routes A2A calls, faked — one <see cref="FakeDialogRoutes"/> per dialog id for the
/// view and the message route, plus the filed work, the delete by session id and the caller's conversation list.
/// A dialog id nobody has used reads as a view with no session, as the real route answers.
/// </summary>
internal sealed class A2aFakeRoutes : HttpMessageHandler
{
    public Dictionary<string, A2aFakeConversation> Conversations { get; } = new(StringComparer.Ordinal);

    /// <summary>What a conversation's routes do once its id is first read — set before a first SendMessage mints one.</summary>
    public Action<FakeDialogRoutes>? OnNew { get; set; }

    public JsonArray Filed { get; } = [];

    public HttpStatusCode FiledWorkStatus { get; set; } = HttpStatusCode.OK;

    public HttpStatusCode DeleteStatus { get; set; } = HttpStatusCode.NoContent;

    /// <summary>False: the delete answers 204 and removes nothing, as for a caller who does not own the conversation.</summary>
    public bool DeleteRemoves { get; set; } = true;

    /// <summary>A refusal the message route answers with instead of accepting, and what it does to the conversation.</summary>
    public (HttpStatusCode Status, JsonObject Body, Action<FakeDialogRoutes>? Then)? Refusal { get; set; }

    public List<string> Requests { get; } = [];

    /// <summary>The projects the view offers a new conversation; null keeps the fake's alpha and beta.</summary>
    public string[]? Projects { get; set; }

    public A2aFakeConversation this[string id] =>
        Conversations.TryGetValue(id, out var found) ? found : Conversations[id] = New(id);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        Requests.Add($"{request.Method} {request.RequestUri.PathAndQuery}");
        if (request.Method == HttpMethod.Delete) return Delete(path[(path.LastIndexOf('/') + 1)..]);
        if (path == "/api/spec-dialog/conversations") return Json(HttpStatusCode.OK, List());
        if (path.EndsWith("/filed-work", StringComparison.Ordinal))
            return Json(FiledWorkStatus, new JsonObject { ["dialogId"] = "d", ["tickets"] = Filed.DeepClone() });
        if (request.Method == HttpMethod.Post) return await PostAsync(request, cancellationToken);
        var conversation = this[Uri.UnescapeDataString(path["/api/spec-dialog/".Length..])];
        var answer = await new HttpMessageInvoker(conversation.Routes, disposeHandler: false).SendAsync(request, cancellationToken);
        if (answer.StatusCode != HttpStatusCode.OK) return answer;
        var view = JsonNode.Parse(await answer.Content.ReadAsStringAsync(cancellationToken))!.AsObject();
        if (Projects is not null)
            view["projects"] = new JsonArray([.. Projects.Select(p => (JsonNode)new JsonObject { ["name"] = p })]);
        if (view["session"] is JsonObject session)
        {
            session["sessionId"] = conversation.SessionId;
            session["lastActivityAt"] = conversation.At;
        }
        return Json(HttpStatusCode.OK, view);
    }

    private async Task<HttpResponseMessage> PostAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!.AsObject();
        var conversation = this[body["dialogId"]!.GetValue<string>()];
        if (Refusal is { } refusal)
        {
            refusal.Then?.Invoke(conversation.Routes);
            return Json(refusal.Status, refusal.Body);
        }
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        return await new HttpMessageInvoker(conversation.Routes, disposeHandler: false).SendAsync(request, ct);
    }

    private HttpResponseMessage Delete(string session)
    {
        if (DeleteStatus == HttpStatusCode.NoContent && DeleteRemoves)
            foreach (var conversation in Conversations.Values.Where(c => c.SessionId == session)) conversation.Routes.Open = false;
        return new HttpResponseMessage(DeleteStatus) { Content = new StringContent(DeleteStatus == HttpStatusCode.Conflict ? "\"a turn\"" : "") };
    }

    private JsonObject List() => new()
    {
        ["conversations"] = new JsonArray([.. Conversations.Values.Select(c => (JsonNode)new JsonObject
        {
            ["sessionId"] = c.SessionId, ["lastActivityAt"] = c.At, ["openDialogId"] = c.Routes.Open ? c.Id : null,
        })]),
        ["total"] = Conversations.Count,
    };

    private A2aFakeConversation New(string id)
    {
        var conversation = new A2aFakeConversation(id, new FakeDialogRoutes()) { SessionId = $"s-{id}" };
        OnNew?.Invoke(conversation.Routes);
        return conversation;
    }

    private static HttpResponseMessage Json(HttpStatusCode status, JsonObject body) =>
        new(status) { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
}

/// <summary>2026-12-15-4d80a: one faked conversation — its routes, session id and last activity.</summary>
internal sealed record A2aFakeConversation(string Id, FakeDialogRoutes Routes)
{
    public string SessionId { get; set; } = "s";

    public DateTimeOffset At { get; set; } = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
}
