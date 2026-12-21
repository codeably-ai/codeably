using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using Moq;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534c: a data layer over a fake catalog and a recording connector — the catalog holds 'shop', a
/// technical database connection approved for the agent 'builder', sliced to orders(id, customer, email) with email
/// masked; PoC 7 holds it, project 'acme' holds it.</summary>
internal sealed class DataLayerDoubles
{
    public const string Connection = "shop";

    public DataLayerDoubles(McpServerEntity? connection = null, IReadOnlyList<string>? pocConnections = null)
    {
        Entity = connection ?? Shop();
        Store.Setup(s => s.GetMcpServers()).Returns(() => [Entity]);
        Store.Setup(s => s.GetProjects()).Returns([Project("acme", [Connection])]);
        Assigned.Setup(a => a.ForPocAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(pocConnections ?? [Connection]);
        Connector.SetupGet(c => c.Type).Returns(ConnectionTypes.Database);
        Connector.Setup(c => c.QueryAsync(It.IsAny<McpServerEntity>(), It.IsAny<CheckedDataQuery>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<McpServerEntity, CheckedDataQuery, int, CancellationToken>((_, q, _, _) => Sent = q)
            .ReturnsAsync(new DataRows(["id", "customer", "email"], [[1L, "Ann", "ann@example.test"]], false));
    }

    public McpServerEntity Entity { get; set; }

    public Mock<IConfigStore> Store { get; } = new();

    public Mock<IAssignedConnections> Assigned { get; } = new();

    public Mock<IDataConnector> Connector { get; } = new();

    public CheckedDataQuery? Sent { get; private set; }

    public DataLayer Layer() => new(Store.Object, new DataAccessRule(Assigned.Object, Store.Object), new DataQueryCheck(),
        new DataRowMask(), new DataLayerConfigSource(), [Connector.Object]);

    public static McpServerEntity Shop() => new(Connection, string.Empty, null, "SHOP_DB",
        ConnectionTypes.Database, ConnectionModes.Technical, null, null, ["builder"], "orders", "prod",
        "postgres", [new ConnectionSliceTable("public.orders", ["id", "customer", "email"], ["email"])], null);

    public static DataCaller Agent(long? poc = 7, string? project = null, string? agentId = "builder") =>
        DataCaller.Agent("run-1", poc, project, agentId, "claude");

    public static DataCaller App(long poc = 7) => DataCaller.App(poc, "ann-person", "Ann");

    private static ProjectEntity Project(string id, IReadOnlyList<string> connections) =>
        new(id, "builder", "tracker", [], null, [], McpServers: connections);
}
