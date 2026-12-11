using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using AgentSmith.Server.Security;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>
/// 2026-12-06-9801c: the two spec-dialog routes talk calls, faked — the view read it polls and the message route it
/// posts to. A post is recorded with its surface nonce; what the conversation does next is <see cref="OnPost"/> and
/// <see cref="OnRead"/>, so a case scripts a turn that answers, asks, offers a draft or never ends.
/// </summary>
internal sealed class FakeDialogRoutes : HttpMessageHandler
{
    public List<(string Role, string Text)> Transcript { get; } = [];

    public bool Open { get; set; }

    /// <summary>2026-12-07-b471b: the transcript indexes the framework said — a notice or a filing line.</summary>
    public HashSet<int> Framework { get; } = [];

    /// <summary>2026-12-07-b471b: the dispatch neither stores the message nor opens the conversation.</summary>
    public bool NeverOpens { get; set; }

    public bool Computing { get; set; }

    /// <summary>2026-12-11-470db: the surface that leads the conversation, as the view reports it.</summary>
    public string? LedBy { get; set; }

    /// <summary>2026-12-11-470dc: the running turn's steps as the view serves them, and how long it computed.</summary>
    public List<(string Kind, string Name, string? Detail, int Seq)> Steps { get; } = [];

    public int ElapsedSeconds { get; set; }

    public JsonObject? Question { get; set; }

    public JsonArray? ProposalQuestions { get; set; }

    public List<JsonObject> Posts { get; } = [];

    public List<string> Paths { get; } = [];

    public List<string?> Nonces { get; } = [];

    public int Reads { get; private set; }

    public HttpStatusCode PostStatus { get; set; } = HttpStatusCode.Accepted;

    public HttpStatusCode ReadStatus { get; set; } = HttpStatusCode.OK;

    public Action<FakeDialogRoutes, JsonObject>? OnPost { get; set; }

    public Action<FakeDialogRoutes>? OnRead { get; set; }

    /// <summary>As the real route: it answers 202 first and its dispatch stores the message later — here, at the next
    /// read after the one that follows the post, so that read still shows the conversation as it was.</summary>
    public bool StoresLate { get; set; }

    private readonly Queue<JsonObject> _late = new();

    private int _lateAfter;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Paths.Add($"{request.Method} {request.RequestUri!.AbsolutePath}");
        if (request.Method == HttpMethod.Post) return Task.FromResult(Post(request));
        Reads++;
        if (_late.Count > 0 && Reads > _lateAfter) Store(_late.Dequeue());
        OnRead?.Invoke(this);
        return Task.FromResult(ReadStatus == HttpStatusCode.OK ? Json(View().ToJsonString()) : new HttpResponseMessage(ReadStatus));
    }

    private HttpResponseMessage Post(HttpRequestMessage request)
    {
        var body = JsonNode.Parse(request.Content!.ReadAsStringAsync().Result)!.AsObject();
        Posts.Add(body);
        Nonces.Add(request.Headers.TryGetValues(AgentSurfaceNonce.Header, out var values) ? values.Single() : null);
        if (PostStatus != HttpStatusCode.Accepted) return new HttpResponseMessage(PostStatus) { Content = new StringContent("refused") };
        if (StoresLate)
        {
            _late.Enqueue(body);
            _lateAfter = Reads + 1;
        }
        else Store(body);
        return new HttpResponseMessage(HttpStatusCode.Accepted);
    }

    /// <summary>A line the framework keeps, as SpecDialogNotices does.</summary>
    public void Notice(string text)
    {
        Framework.Add(Transcript.Count);
        Transcript.Add(("assistant", text));
    }

    private void Store(JsonObject body)
    {
        if (NeverOpens) return;
        Open = true;
        Transcript.Add(("user", body["text"]!.GetValue<string>()));
        OnPost?.Invoke(this, body);
    }

    private JsonObject View() => new()
    {
        ["dialogId"] = "d",
        ["session"] = Open ? Session() : null,
        ["projects"] = new JsonArray(new JsonObject { ["name"] = "alpha" }, new JsonObject { ["name"] = "beta" }),
        ["question"] = Question?.DeepClone(),
        ["turn"] = new JsonObject
        {
            ["computing"] = Computing, ["elapsedSeconds"] = ElapsedSeconds,
            ["steps"] = new JsonArray([.. Steps.Select(s => (JsonNode)new JsonObject
            {
                ["kind"] = s.Kind, ["name"] = s.Name, ["detail"] = s.Detail, ["seq"] = s.Seq,
            })]),
        },
    };

    private JsonObject Session() => new()
    {
        ["sessionId"] = "s1",
        ["transcript"] = new JsonArray([.. Transcript.Select((t, index) => (JsonNode)new JsonObject
        {
            ["role"] = t.Role, ["text"] = t.Text, ["frameworkLine"] = Framework.Contains(index) ? true : null,
        })]),
        ["proposal"] = ProposalQuestions is null ? null : new JsonObject { ["questions"] = ProposalQuestions.DeepClone() },
        ["ledBy"] = LedBy,
    };

    private static HttpResponseMessage Json(string text) =>
        new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") };
}
