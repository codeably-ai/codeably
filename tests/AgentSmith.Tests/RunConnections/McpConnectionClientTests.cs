using System.ComponentModel;
using System.Text.Json;
using AgentSmith.Application.Services.Connections;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Services.Connections;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Server;
using Moq;

namespace AgentSmith.Tests.RunConnections;

/// <summary>
/// 2026-12-20-7534g: the real client against an in-process MCP server on loopback — it lists the server's tools with
/// their readOnlyHint, calls one with its arguments, sends the auth secret as a bearer, and an address nobody answers
/// on throws <see cref="DataSourceException"/> naming the connection.
/// </summary>
public sealed class McpConnectionClientTests
{
    [Theory]
    [InlineData(ConnectionTransports.Auto)]
    [InlineData(ConnectionTransports.StreamableHttp)]
    public async Task OpenAsync_InProcessServer_ListsAndCallsTools_WithBearer(string transport)
    {
        string? seen = null;
        await using var app = await StartAsync(header => seen = header);
        var client = Client("s3cr3t");

        await using var session = await client.OpenAsync(Connection(Address(app), transport), default);
        var tools = await session.ListToolsAsync(default);
        var answer = await session.CallAsync("echo", new Dictionary<string, object?> { ["text"] = "hello" }, default);

        tools.Should().ContainSingle(t => t.Name == "echo" && t.ReadOnlyHint == true);
        answer.Should().Be("echo: hello");
        seen.Should().Be("Bearer s3cr3t");
    }

    [Fact]
    public async Task RunMount_InProcessServer_CallsListedTool_AndLogsIt()
    {
        await using var app = await StartAsync(_ => { });
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana(tools: ["echo"]) with { Url = Address(app) });
        var factory = new ConnectionToolHostFactory(
            new ConnectionSelection(d.Data.Store.Object), Client("s3cr3t"), d.Data.Layer(),
            d.Data.Recorder(), new ConnectionTrail(d.Events.Object,
                Mock.Of<IRunContextAccessor>(), NullLogger<ConnectionTrail>.Instance));

        await using var host = await factory.OpenAsync(ConnectionDoubles.Pipeline(), true, default);
        var listed = await host!.ConnectionCall("grafana");
        var answer = await host.ConnectionCall("grafana", "echo", JsonDocument.Parse("{\"text\":\"loki\"}").RootElement);

        listed.Should().Contain("echo");
        answer.Should().Be("echo: loki");
        d.Data.Logged.Should().ContainSingle().Which.Outcome.Should().Be(DataAccessWords.Answered);
        d.Trail.Should().BeEmpty();
    }

    [Fact]
    public async Task OpenAsync_NobodyAnswers_ThrowsDataSourceException_NamingTheConnection()
    {
        var client = Client(null);

        var open = () => client.OpenAsync(Connection("http://127.0.0.1:9/mcp", ConnectionTransports.StreamableHttp), default);

        (await open.Should().ThrowAsync<DataSourceException>()).Which.Message.Should().Contain("'crm'").And.NotContain("127.0.0.1");
    }

    private static McpConnectionClient Client(string? secret)
    {
        var secrets = new Mock<ISecretValues>();
        secrets.Setup(s => s.Resolve("CRM_TOKEN")).Returns(secret);
        return new McpConnectionClient(secrets.Object, NullLoggerFactory.Instance);
    }

    private static McpServerEntity Connection(string url, string transport) =>
        new("crm", transport, url, "CRM_TOKEN", Tools: ["echo"]);

    private static async Task<WebApplication> StartAsync(Action<string?> authorization)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddMcpServer().WithHttpTransport(o => o.Stateless = true)
            .WithTools([McpServerTool.Create(Echo, new McpServerToolCreateOptions { Name = "echo", ReadOnly = true })]);
        var app = builder.Build();
        app.Use((http, next) => { authorization(http.Request.Headers.Authorization.FirstOrDefault()); return next(http); });
        app.MapMcp("/mcp");
        await app.StartAsync();
        return app;
    }

    [Description("Echoes the text.")]
    private static string Echo(string text) => $"echo: {text}";

    private static string Address(WebApplication app) =>
        app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First() + "/mcp";
}
