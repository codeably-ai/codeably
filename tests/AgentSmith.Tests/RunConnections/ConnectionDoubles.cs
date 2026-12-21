using System.Text.Json;
using AgentSmith.Application.Services.Connections;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Events;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Tests.DataAccess;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.RunConnections;

/// <summary>2026-12-20-7534g: a project 'p' run by agent 'coder' with the connections given; an MCP server that offers
/// query_loki (read-only hint) and create_dashboard and answers every call "loki: 3 lines"; a connection named 'down' does
/// not answer. Trail lines and access log entries are kept.</summary>
internal sealed class ConnectionDoubles
{
    public ConnectionDoubles(params McpServerEntity[] connections)
    {
        Data.Store.Setup(s => s.GetMcpServers()).Returns(connections);
        Data.Store.Setup(s => s.GetProjects()).Returns([new ProjectEntity("p", "coder", "tracker", [], null, [], McpServers: [.. connections.Select(c => c.Id)])]);
        Session.Setup(s => s.ListToolsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            [new ConnectionToolInfo("query_loki", "Runs a LogQL query", JsonDocument.Parse("{\"type\":\"object\"}").RootElement, true),
             new ConnectionToolInfo("create_dashboard", "Creates a dashboard", JsonDocument.Parse("{\"type\":\"object\"}").RootElement, false)]);
        Session.Setup(s => s.CallAsync(It.IsAny<string>(), It.IsAny<IReadOnlyDictionary<string, object?>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync("loki: 3 lines");
        Clients.Setup(c => c.OpenAsync(It.Is<McpServerEntity>(e => e.Id != "down"), It.IsAny<CancellationToken>())).ReturnsAsync(Session.Object);
        Clients.Setup(c => c.OpenAsync(It.Is<McpServerEntity>(e => e.Id == "down"), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DataSourceException("Connection 'down' did not answer (HttpRequestException)."));
        Events.Setup(e => e.PublishAsync(It.IsAny<RunEvent>(), It.IsAny<CancellationToken>()))
            .Callback<RunEvent, CancellationToken>((e, _) => { if (e is L1StepDetailEvent d) Trail.Add(d.Detail); })
            .Returns(Task.CompletedTask);
    }

    public DataLayerDoubles Data { get; } = new();

    public Mock<IMcpConnections> Clients { get; } = new();

    public Mock<IMcpConnectionSession> Session { get; } = new();

    public Mock<IEventPublisher> Events { get; } = new();

    public List<string> Trail { get; } = [];

    public ConnectionToolHostFactory Factory() => new(new ConnectionSelection(Data.Store.Object), Clients.Object, Data.Layer(), Data.Recorder(),
        new ConnectionTrail(Events.Object, Mock.Of<IRunContextAccessor>(), NullLogger<ConnectionTrail>.Instance));

    public static PipelineContext Pipeline()
    {
        var pipeline = new PipelineContext();
        pipeline.Set(ContextKeys.RunId, "run-7534g");
        pipeline.Set(ContextKeys.ProjectName, "p");
        pipeline.Set(ContextKeys.AgentId, "coder");
        return pipeline;
    }

    public static McpServerEntity Grafana(string id = "grafana", string mode = ConnectionModes.Technical, IReadOnlyList<string>? approved = null,
        IReadOnlyList<string>? tools = null) =>
        new(id, ConnectionTransports.Auto, "https://grafana.example/mcp", "GRAFANA_TOKEN", ConnectionTypes.Mcp, mode, null, null,
            approved ?? ["coder"], "logs and dashboards", "prod", Tools: tools ?? ["query_loki"]);
}
