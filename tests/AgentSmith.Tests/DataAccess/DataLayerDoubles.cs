using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using Microsoft.Extensions.Logging.Abstractions;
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
        Connector.Setup(c => c.QueryAsync(It.IsAny<McpServerEntity>(), It.IsAny<CheckedDataQuery>(), It.IsAny<DataSourceCall>(), It.IsAny<CancellationToken>()))
            .Callback<McpServerEntity, CheckedDataQuery, DataSourceCall, CancellationToken>((_, q, call, _) => (Sent, Call) = (q, call))
            .ReturnsAsync(new DataRows(["id", "customer", "email"], [[1L, "Ann", "ann@example.test"]], false));
    }

    public McpServerEntity Entity { get; set; }

    public Mock<IConfigStore> Store { get; } = new();

    public Mock<IAssignedConnections> Assigned { get; } = new();

    public Mock<IDataConnector> Connector { get; } = new();

    public CheckedDataQuery? Sent { get; private set; }

    /// <summary>2026-12-20-7534d: how the connector was called — its timeout and a delegated read's access token.</summary>
    public DataSourceCall? Call { get; private set; }

    /// <summary>2026-12-20-7534d: the delegated grants and consents (none by default) and the person's tokens.</summary>
    public Mock<IDelegatedAccess> Delegated { get; } = new();

    public Mock<IDelegatedTokens> Tokens { get; } = new();

    /// <summary>2026-12-21-09b1a: the stored scope Tests (none by default), the app-only mail tokens, and the fingerprint
    /// under an Entra authority of tenant-1 whose audience is the sign-in app 'client-1'.</summary>
    public Mock<IConnectionScopeTests> ScopeTests { get; } = new();

    public Mock<IMailAppTokens> AppTokens { get; } = new();

    public MailScopeFingerprint Fingerprints { get; } = new(new DelegatedConnectionCheck(
        new AgentSmith.Contracts.Models.Configuration.TokenAuthorityConfig { Authority = "https://login.microsoftonline.com/tenant-1/v2.0", Audience = "client-1" }));

    /// <summary>2026-12-20-7534f: the access log; it keeps what it is given unless <see cref="LogFails"/>.</summary>
    public List<DataAccessRecord> Logged { get; } = [];

    public bool LogFails { get; set; }

    /// <summary>The layer; 2026-12-20-7534d: over another connector (the mail one) or another consent check when given.</summary>
    public DataLayer Layer(IDataConnector? connector = null, IDelegatedAccess? delegated = null) =>
        new(Store.Object, Rule(delegated), new DataQueryCheck(),
            new DataRowMask(), new DataLayerConfigSource(), [connector ?? Connector.Object], Recorder(), new DataSourceCalls(Tokens.Object, AppTokens.Object));

    public DataAccessRule Rule(IDelegatedAccess? delegated = null) =>
        new(Assigned.Object, Store.Object, delegated ?? Delegated.Object, ScopeTests.Object, Fingerprints);

    public DataAccessRecorder Recorder()
    {
        var log = new Mock<IDataAccessLog>();
        log.Setup(l => l.RecordAsync(It.IsAny<DataAccessRecord>(), It.IsAny<CancellationToken>()))
            .Returns<DataAccessRecord, CancellationToken>((r, _) =>
            {
                if (LogFails) throw new InvalidOperationException("database down");
                Logged.Add(r);
                return Task.CompletedTask;
            });
        return new DataAccessRecorder(log.Object, Store.Object, TimeProvider.System, NullLogger<DataAccessRecorder>.Instance);
    }

    public static McpServerEntity Shop() => new(Connection, string.Empty, null, "SHOP_DB",
        ConnectionTypes.Database, ConnectionModes.Technical, null, null, ["builder"], "orders", "prod",
        "postgres", [new ConnectionSliceTable("public.orders", ["id", "customer", "email"], ["email"])], null);

    public static DataCaller Agent(long? poc = 7, string? project = null, string? agentId = "builder") =>
        DataCaller.Agent("run-1", poc, project, agentId, "claude");

    public static DataCaller App(long poc = 7) => DataCaller.App(poc, "ann-person", "Ann");

    private static ProjectEntity Project(string id, IReadOnlyList<string> connections) =>
        new(id, "builder", "tracker", [], null, [], McpServers: connections);
}
