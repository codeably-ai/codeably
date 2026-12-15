using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.A2a;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Server.Mcp.Talk;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>2026-12-15-4d80a: POST /api/a2a's dispatcher over <see cref="A2aFakeRoutes"/>, called with a bearer.</summary>
internal sealed class A2aRig
{
    public A2aFakeRoutes Routes { get; } = new();

    public AgentSurfaceNonce Nonce { get; } = new();

    public int WaitSeconds { get; set; } = 5;

    public bool Enabled { get; set; } = true;

    public string? Version { get; set; } = "1.0";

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

    private A2aDispatcher Dispatcher()
    {
        var invoker = new McpRouteInvoker(new OneClient(Routes), new McpServerAddress(new LoopbackServer()), new McpRequestBuilder(), Nonce);
        var routes = new TalkRoutes(invoker, new TalkViewReader());
        var tasks = new A2aConversationTasks(routes, new A2aTaskComposer());
        return new A2aDispatcher(
        [
            new A2aSendMessage(tasks, routes, new TalkTurnWait()), new A2aGetTask(tasks), new A2aListTasks(tasks, routes),
            new A2aCancelTask(tasks, routes),
        ], NullLogger<A2aDispatcher>.Instance);
    }

    private DefaultHttpContext Caller(string body)
    {
        var services = new ServiceCollection().AddLogging()
            .AddSingleton(new DialogueGlobalConfig { A2aWaitSeconds = WaitSeconds, A2aEnabled = Enabled });
        var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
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
