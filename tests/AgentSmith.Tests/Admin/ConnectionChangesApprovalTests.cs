using AgentSmith.Application.Services.Admin;
using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Admin;

/// <summary>
/// 2026-12-20-7534b: the admin assistant reaches the connection catalogue only like the studio — an mcp-servers change
/// needs connections.write, and a project change adding another owner's connection is refused; the config run refuses
/// the whole draft up front, so nothing is applied.
/// </summary>
public sealed class ConnectionChangesApprovalTests
{
    private readonly Mock<IConfigStore> _store = new();
    private readonly Mock<ISecretVault> _vault = new();

    public ConnectionChangesApprovalTests()
    {
        _store.Setup(s => s.GetChanges()).Returns([]);
        _store.Setup(s => s.GetMcpServers()).Returns([new McpServerEntity("warehouse", "", null, null, Owner: new ConnectionOwner("bob-sub", "Bob"))]);
        _store.Setup(s => s.GetProjects()).Returns([new ProjectEntity("shop", "a", "t", [], null, [])]);
    }

    [Fact]
    public async Task AssistantEditMcpServer_WithoutConnectionsWrite_IsRefused()
    {
        var item = new ConfigChangeItem(ConfigChangeItem.Upsert, "mcp-servers", "warehouse", """{"transport":"http"}""", null);

        var report = await Applier().ApplyAsync(Request(item, new ConnectionGrant("ann-sub", MayWrite: false)), "run-1", CancellationToken.None);

        report.Applied.Should().BeFalse();
        report.Line.Should().Contain("connections.write").And.Contain("upsert mcp-servers/warehouse");
        _store.Verify(s => s.UpsertMcpServer(It.IsAny<McpServerEntity>(), It.IsAny<ChangeAttribution>()), Times.Never);
    }

    [Fact]
    public async Task AssistantProjectChange_AddingAnotherOwnersConnection_IsRefused()
    {
        var item = new ConfigChangeItem(ConfigChangeItem.Upsert, "projects", "shop", """{"agent":"a","mcpServers":["warehouse"]}""", null);

        var report = await Applier().ApplyAsync(Request(item, new ConnectionGrant("ann-sub", MayWrite: false)), "run-2", CancellationToken.None);

        report.Applied.Should().BeFalse();
        report.Line.Should().Contain("'warehouse'");
        _store.Verify(s => s.UpsertProject(It.IsAny<ProjectEntity>(), It.IsAny<ChangeAttribution>()), Times.Never);
    }

    [Fact]
    public void Refusal_WithConnectionsWrite_IsNone() =>
        new ConnectionChangesApproval(_store.Object).Refusal(
            [new ConfigChangeItem(ConfigChangeItem.Delete, "mcp-servers", "warehouse", null, "{}")], "ann-sub", mayWriteConnections: true)
            .Should().BeNull();

    private static ConfigChangeRequest Request(ConfigChangeItem item, ConnectionGrant grant) =>
        new([item], "ada", MayWriteSecrets: true, grant);

    private ConfigChangeApplier Applier() => new(_store.Object, new ConfigEntityKinds(), new OrphanedSecretValues(_vault.Object),
        new ConnectionChangesApproval(_store.Object), NullLogger<ConfigChangeApplier>.Instance);
}
