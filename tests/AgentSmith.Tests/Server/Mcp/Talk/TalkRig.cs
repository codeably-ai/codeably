using System.Text.Json;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Mcp;
using AgentSmith.Server.Mcp.Talk;
using AgentSmith.Server.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace AgentSmith.Tests.Server.Mcp.Talk;

/// <summary>2026-12-06-9801c: talk's caller over <see cref="FakeDialogRoutes"/>, called as an MCP caller with a bearer.</summary>
internal sealed class TalkRig
{
    public FakeDialogRoutes Routes { get; } = new();

    public AgentSurfaceNonce Nonce { get; } = new();

    public int WaitSeconds { get; set; } = 5;

    public async Task<(string Text, bool IsError)> TalkAsync(object arguments)
    {
        var result = await Tool().CallAsync(Caller(), Context(arguments), CancellationToken.None);
        return (string.Join("", result.Content.OfType<TextContentBlock>().Select(c => c.Text)), result.IsError == true);
    }

    private TalkCaller Tool()
    {
        var invoker = new McpRouteInvoker(new OneClient(Routes), new McpServerAddress(new LoopbackServer()), new McpRequestBuilder(), Nonce);
        return new TalkCaller(new TalkRequestReader(), new TalkRoutes(invoker, new TalkViewReader()),
            new TalkTurnWait(), new TalkAnswer(), new McpResultRenderer(new McpJsonCompactor(), new McpArrayPager()),
            new AgentSmith.Server.Services.SpecDialog.TurnMilestoneReader());
    }

    private DefaultHttpContext Caller()
    {
        var services = new ServiceCollection().AddSingleton(new DialogueGlobalConfig { McpTalkWaitSeconds = WaitSeconds });
        var http = new DefaultHttpContext { RequestServices = services.BuildServiceProvider() };
        http.Request.Headers.Authorization = "Bearer agent";
        return http;
    }

    // 2026-12-11-470dd: the SDK's request context, as tools/call hands it — over a server with nowhere to send, and no
    // progressToken, so nothing is notified; the real endpoint's progress is McpTalkProgressTests'.
    private static RequestContext<CallToolRequestParams> Context(object arguments)
    {
        var server = McpServer.Create(new StreamServerTransport(Stream.Null, Stream.Null), new McpServerOptions());
        return new RequestContext<CallToolRequestParams>(server, new JsonRpcRequest { Method = RequestMethods.ToolsCall })
        {
            Params = new CallToolRequestParams
            {
                Name = TalkCaller.ToolName,
                Arguments = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonSerializer.Serialize(arguments))!,
            },
        };
    }

    private sealed class OneClient(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }
}
