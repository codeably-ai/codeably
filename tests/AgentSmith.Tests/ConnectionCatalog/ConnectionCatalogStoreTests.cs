using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Exceptions;
using AgentSmith.Tests.ConfigStudio;
using FluentAssertions;

namespace AgentSmith.Tests.ConnectionCatalog;

/// <summary>
/// 2026-12-20-7534b: the connection catalogue grows out of mcp_servers — an entry written before reads as an MCP server
/// used technically, the auth names a catalog secret that then cannot be deleted, a project names connections it is
/// given, and a project's connections are replaced without touching the rest of its entry.
/// </summary>
public sealed class ConnectionCatalogStoreTests : IDisposable
{
    private readonly DbConfigTestHarness _h = new();
    private static readonly ChangeAttribution Tester = new("tester");

    private const string Yaml = """
        agents:
          claude-default: { type: claude, model: sonnet-4 }
        repos:
          test-repo: { type: github, url: https://github.com/test/repo, auth: token }
        trackers:
          test-ado: { type: azure_devops, organization: testorg, project: TestProject, auth: token }
        secrets:
          token: ${CODEABLY_TEST_TOKEN}
          db_password: ${CODEABLY_TEST_DB_PASSWORD}
        mcp_servers:
          legacy: { transport: http, url: https://mcp.example.internal }
          warehouse: { transport: '', type: database, auth: db_password, owner: { principal: ann-sub, name: Ann } }
        projects:
          testproject:
            agent: claude-default
            tracker: test-ado
            repos: [{ repo: test-repo, default_branch: develop }]
            pipeline: code
            mcp_servers: [warehouse]
        """;

    [Fact]
    public void McpServerEntity_WithoutType_ReadsAsMcpTechnical()
    {
        _h.Import(Yaml);

        var legacy = _h.Store.GetMcpServers().Single(c => c.Id == "legacy");

        (legacy.Type, legacy.Mode, legacy.Owner).Should().Be((ConnectionTypes.Mcp, ConnectionModes.Technical, (ConnectionOwner?)null));
    }

    [Fact]
    public void UpsertMcpServer_UnknownSecret_IsRefused()
    {
        _h.Import(Yaml);

        var act = () => _h.Store.UpsertMcpServer(new McpServerEntity("x", "http", null, "ghost"), Tester);

        act.Should().Throw<ConfigurationException>().WithMessage("*connection 'x'*unknown secret 'ghost'*");
    }

    [Fact]
    public void UpsertMcpServer_UnknownTypeOrMode_IsRefused()
    {
        _h.Import(Yaml);

        _h.Store.Invoking(s => s.UpsertMcpServer(new McpServerEntity("x", "", null, null, Type: "ftp"), Tester))
            .Should().Throw<ConfigurationException>().WithMessage("*type 'ftp'*");
        _h.Store.Invoking(s => s.UpsertMcpServer(new McpServerEntity("x", "", null, null, Mode: "shared"), Tester))
            .Should().Throw<ConfigurationException>().WithMessage("*mode 'shared'*");
    }

    [Fact]
    public void DeleteSecret_NamedByConnection_IsRefused()
    {
        _h.Import(Yaml);

        var act = () => _h.Store.DeleteSecret("db_password", Tester);

        act.Should().Throw<ConfigurationException>().WithMessage("*mcp_server/warehouse*");
    }

    [Fact]
    public void DeleteMcpServer_NamedByAProject_IsRefused()
    {
        _h.Import(Yaml);

        var act = () => _h.Store.DeleteMcpServer("warehouse", Tester);

        act.Should().Throw<ConfigurationException>().WithMessage("*project/testproject*");
    }

    [Fact]
    public void UpsertMcpServer_TheGrownFields_RoundTrip_AndAbsentOnesKeepTheStoredValue()
    {
        _h.Import(Yaml);
        _h.Store.UpsertMcpServer(new McpServerEntity("warehouse", "", "sql://db", "db_password", "database", "delegated",
            Frame: new ConnectionFrame(5, "finance only"), ApprovedAgents: ["claude"], Description: "orders", Environment: "Prod"), Tester);

        _h.Store.UpsertMcpServer(new McpServerEntity("warehouse", "", "sql://db", "db_password", "database", "delegated"), Tester);

        var stored = _h.Store.GetMcpServers().Single(c => c.Id == "warehouse");
        stored.Owner.Should().Be(new ConnectionOwner("ann-sub", "Ann"));
        stored.Frame.Should().Be(new ConnectionFrame(5, "finance only"));
        stored.ApprovedAgents.Should().Equal("claude");
        (stored.Mode, stored.Description, stored.Environment).Should().Be(("delegated", null, null));
    }

    [Fact]
    public void AssignConnections_ReplacesTheProjectsList_AndKeepsTheRestOfItsEntry()
    {
        _h.Import(Yaml);

        _h.Store.AssignConnections("testproject", ["legacy"], Tester);

        _h.Store.GetProjects().Single().McpServers.Should().Equal("legacy");
        _h.Store.ExportYaml().Should().Contain("default_branch: develop", "only the connections were written");
        _h.Store.Invoking(s => s.AssignConnections("testproject", ["ghost"], Tester))
            .Should().Throw<ConfigurationException>().WithMessage("*unknown connection*'ghost'*");
    }

    [Fact]
    public void UpsertProject_UnknownConnection_IsRefused_AndAbsentKeepsTheStoredList()
    {
        _h.Import(Yaml);
        var project = _h.Store.GetProjects().Single();

        _h.Store.Invoking(s => s.UpsertProject(project with { McpServers = ["ghost"] }, Tester))
            .Should().Throw<ConfigurationException>().WithMessage("*unknown connection 'ghost'*");
        _h.Store.UpsertProject(project with { McpServers = null }, Tester);

        _h.Store.GetProjects().Single().McpServers.Should().Equal("warehouse");
    }

    [Fact]
    public void ConfigImport_RoundTripsConnections()
    {
        _h.Import(Yaml);

        using var second = new DbConfigTestHarness();
        second.Import(_h.Store.ExportYaml());

        second.Store.GetMcpServers().Should().BeEquivalentTo(_h.Store.GetMcpServers());
        second.Store.GetProjects().Single().McpServers.Should().Equal("warehouse");
    }

    public void Dispose() => _h.Dispose();
}
