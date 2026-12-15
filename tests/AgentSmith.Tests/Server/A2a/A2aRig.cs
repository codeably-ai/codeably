using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.SpecDialog;
using AgentSmith.Tests.Server.Mcp.Talk;
using AgentSmith.Tests.TestHelpers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80a: POST /api/a2a's dispatcher over <see cref="A2aFakeRoutes"/>, called with a bearer.</summary>
internal sealed class A2aRig
{
    public A2aFakeRoutes Routes { get; } = new();

    public AgentSurfaceNonce Nonce { get; } = new();

    public int WaitSeconds { get; set; } = 5;

    public bool Enabled { get; set; } = true;

    /// <summary>2026-12-15-4d80c: push as the calls see it — dialogue.a2a_push_enabled, the cap, and the parts.</summary>
    public bool PushEnabled { get; set; }

    public int PushCap { get; set; } = 5;

    public A2aPushParts Push { get; } = new();

    public string? Version { get; set; } = "1.0";

    /// <summary>2026-12-15-4d80c: the caller's subject claim; none calls as the anonymous owner.</summary>
    public string? Subject { get; set; }

    public string? Query { get; set; }

    /// <summary>The JSON-RPC response to one call; its HTTP status is <see cref="LastStatus"/>.</summary>
    public async Task<JsonObject> CallAsync(string method, object? parameters = null) =>
        await SendAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = 1, method, @params = parameters ?? new { } }));

    public int LastStatus { get; private set; }

    public async Task<JsonObject> SendAsync(string body)
    {
        var http = Caller(body);
        await Dispatcher().HandleAsync(http).ContinueWith(t => t.Result.ExecuteAsync(http)).Unwrap();
        LastStatus = http.Response.StatusCode;
        var text = Encoding.UTF8.GetString(((MemoryStream)http.Response.Body).ToArray());
        return text.Length == 0 ? [] : JsonNode.Parse(text)!.AsObject();
    }

    /// <summary>The task of a successful SendMessage.</summary>
    public async Task<JsonObject> SendMessageAsync(object parameters) =>
        (await CallAsync("SendMessage", parameters))["result"]!["task"]!.AsObject();

    /// <summary>An open conversation on the id, an exchange already in it.</summary>
    public FakeDialogRoutes Opened(string id)
    {
        var routes = Routes[id].Routes;
        routes.Open = true;
        routes.Transcript.AddRange([("user", "Add a dark mode"), ("assistant", "Which screens?")]);
        return routes;
    }

    public static string State(JsonObject task) => task["status"]!["state"]!.GetValue<string>();

    public static object Message(string text) => new { messageId = "m1", role = "ROLE_USER", parts = new[] { new { text } } };

    public static object Text(string text, string? taskId = null, string? contextId = null) =>
        new { message = new { messageId = "m1", role = "ROLE_USER", parts = new[] { new { text } }, taskId, contextId } };

    public A2aStepClock Clock { get; } = new();

    public CapturingLogger<A2aDispatcher> Logger { get; } = new();

    /// <summary>2026-12-15-4d80b: the raw answer of a streaming call, its headers, and the HTTP context it ran on.</summary>
    public async Task<(string Body, HttpResponse Response)> StreamAsync(string method, object parameters, CancellationToken ct = default)
    {
        var http = Caller(JsonSerializer.Serialize(new { jsonrpc = "2.0", id = "s-7", method, @params = parameters }));
        http.RequestAborted = ct;
        await (await Dispatcher().HandleAsync(http)).ExecuteAsync(http);
        LastStatus = http.Response.StatusCode;
        return (Encoding.UTF8.GetString(((MemoryStream)http.Response.Body).ToArray()), http.Response);
    }

    internal A2aTaskStream Stream(TalkRoutes routes) =>
        new(routes, new TurnMilestoneReader(), new A2aTaskComposer(), Clock);

    internal TalkRoutes TalkRoutes() =>
        new(new McpRouteInvoker(new OneClient(Routes), new McpServerAddress(new LoopbackServer()), new McpRequestBuilder(), Nonce),
            new TalkViewReader());

    private A2aDispatcher Dispatcher()
    {
        var routes = TalkRoutes();
        var tasks = new A2aConversationTasks(routes, new A2aTaskComposer());
        var sender = new A2aMessageSender(tasks, routes, new TalkTurnWait());
        var push = Push.OnSend(TalkRoutes);
        return new A2aDispatcher(
        [
            new A2aSendMessage(tasks, sender, routes, new TalkTurnWait(), push), new A2aGetTask(tasks), new A2aListTasks(tasks, routes),
            new A2aCancelTask(tasks, routes), .. Push.Methods(tasks, TalkRoutes),
        ],
        [new A2aSendStreamingMessage(sender, new A2aTaskComposer(), Stream(routes), push), new A2aSubscribeToTask(tasks, Stream(routes))],
        Logger);
    }

    private DefaultHttpContext Caller(string body)
    {
        var services = new ServiceCollection().AddLogging()
            .AddSingleton(new DialogueGlobalConfig
            {
                A2aWaitSeconds = WaitSeconds, A2aEnabled = Enabled, A2aPushEnabled = PushEnabled, A2aPushConfigsPerTask = PushCap,
            });
        var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        if (Subject is not null) http.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", Subject)], "test"));
        http.Request.Method = "POST";
        http.Request.Headers.Authorization = "Bearer agent";
        if (Version is not null) http.Request.Headers["A2A-Version"] = Version;
        if (Query is not null) http.Request.QueryString = new QueryString(Query);
        http.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
        http.Response.Body = new MemoryStream();
        return http;
    }

    private sealed class OneClient(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
