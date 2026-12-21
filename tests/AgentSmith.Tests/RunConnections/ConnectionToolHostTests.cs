using System.Text.Json;
using AgentSmith.Application.Services.Connections;
using AgentSmith.Contracts.Commands;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Moq;

namespace AgentSmith.Tests.RunConnections;

/// <summary>2026-12-20-7534g: a run mounts only its project's technical connections that approve its agent, each left-out
/// one named on the trail; a tool is called only when the entry lists it; every call writes an access log entry; an
/// unreachable server is left out and the run goes on.</summary>
public sealed class ConnectionToolHostTests
{
    [Fact]
    public async Task ConnectionToolHost_DelegatedConnection_IsSkippedWithTrailLine()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana("mail", ConnectionModes.Delegated), ConnectionDoubles.Grafana());

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);

        host!.Answered.Select(c => c.Id).Should().Equal("grafana");
        d.Trail.Should().ContainSingle().Which.Should().Contain("'mail'").And.Contain("delegated");
    }

    [Fact]
    public async Task ConnectionToolHost_AgentNotApproved_IsNotMounted()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana(approved: ["someone-else"]));

        var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);

        host.Should().BeNull();
        d.Clients.Verify(c => c.OpenAsync(It.IsAny<McpServerEntity>(), It.IsAny<CancellationToken>()), Times.Never);
        d.Trail.Should().ContainSingle().Which.Should().Contain("does not approve agent 'coder'").And.Contain("mcp_servers.grafana.approved_agents");
    }

    [Fact]
    public async Task ConnectionToolHost_EmptyToolsList_OffersNone()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana(tools: []));

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);

        host!.ConnectionTools("grafana").Should().Contain("offers no tools").And.Contain("mcp_servers.grafana.tools");
        (await host.ConnectionCall("grafana", "query_loki")).Should().Contain("not listed in mcp_servers.grafana.tools");
    }

    [Fact]
    public async Task ConnectionToolHost_ListsOnlyListedTools()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana());

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);

        host!.ConnectionTools("grafana").Should().Contain("query_loki").And.NotContain("create_dashboard");
        host.GetTools(null, null).Select(t => t.Name).Should().Equal("connection_call");
        (await host.ConnectionCall("grafana")).Should().Contain("query_loki", "without a tool it lists what the connection offers");
    }

    [Fact]
    public async Task ConnectionCall_ToolNotListed_IsRefusedNamingTheKey()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana());

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);
        var answer = await host!.ConnectionCall("grafana", "create_dashboard", JsonDocument.Parse("{}").RootElement);

        answer.Should().Contain("Tool 'create_dashboard' is not listed in mcp_servers.grafana.tools");
        d.Session.Verify(s => s.CallAsync("create_dashboard", It.IsAny<IReadOnlyDictionary<string, object?>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ConnectionCall_AnyCall_WritesAccessEntry()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana());

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);
        var answered = await host!.ConnectionCall("grafana", "query_loki", JsonDocument.Parse("{\"query\":\"{app=\\\"shop\\\"}\"}").RootElement);
        await host.ConnectionCall("grafana", "create_dashboard");

        answered.Should().Be("loki: 3 lines");
        d.Data.Logged.Should().HaveCount(2);
        var entry = d.Data.Logged[0];
        (entry.Action, entry.Outcome, entry.Caller.RunId, entry.Caller.Project, entry.Connection, entry.Environment)
            .Should().Be((DataAccessWords.Call, DataAccessWords.Answered, "run-7534g", "p", "grafana", "prod"));
        entry.QueryJson.Should().Contain("query_loki").And.Contain("app=");
        d.Data.Logged[1].Outcome.Should().Be(DataAccessWords.Refused);
    }

    [Fact]
    public async Task ConnectionCall_LogFails_ReturnsNoResult()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana());
        d.Data.LogFails = true;

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);

        (await host!.ConnectionCall("grafana", "query_loki")).Should().StartWith(AgentSmith.Application.Services.Data.DataAccessRecorder.NotRecorded);
    }

    [Fact]
    public async Task McpConnectionClient_UnreachableServer_FailsOpen()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana("down"), ConnectionDoubles.Grafana());

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);

        host!.Answered.Select(c => c.Id).Should().Equal("grafana");
        d.Trail.Should().ContainSingle().Which.Should().Contain("'down' did not answer").And.Contain("left out of this run");
    }

    [Fact]
    public async Task ConnectionToolHost_NotMounting_DropsAPreviousStepsConnections()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana());
        var pipeline = ConnectionDoubles.Pipeline();
        await using var first = await d.Factory().OpenAsync(pipeline, true, default);

        var none = await d.Factory().OpenAsync(pipeline, false, default);

        none.Should().BeNull();
        pipeline.Has(ContextKeys.RunConnections).Should().BeFalse();
        ConnectionsPromptSection.Build(pipeline).Should().BeEmpty();
    }

    [Fact]
    public async Task ConnectionsSection_NamesWhatAnswered()
    {
        var d = new ConnectionDoubles(ConnectionDoubles.Grafana());
        var pipeline = ConnectionDoubles.Pipeline();

        await using var host = await d.Factory().OpenAsync(pipeline, true, default);

        ConnectionsPromptSection.Build(pipeline).Should().Contain("- grafana (mcp, prod): logs and dashboards");
    }

    [Fact]
    public async Task ConnectionToolHost_DatabaseConnection_JoinsThroughDataRead()
    {
        var shop = AgentSmith.Tests.DataAccess.DataLayerDoubles.Shop() with { ApprovedAgents = ["coder"] };
        var d = new ConnectionDoubles(shop);

        await using var host = await d.Factory().OpenAsync(ConnectionDoubles.Pipeline(), true, default);

        host!.GetTools(null, null).Select(t => t.Name).Should().Equal("connection_call");
        (await host.ConnectionCall("shop")).Should().Contain("public.orders");
        var rows = await host.ConnectionCall("shop", "query",
            JsonDocument.Parse("{\"table\":\"public.orders\",\"columns\":[\"id\",\"email\"],\"order_by\":[{\"column\":\"id\"}],\"limit\":5}").RootElement);
        rows.Should().Contain("***", "a masked column reaches an agent masked").And.NotContain("ann@example.test");
        d.Data.Sent!.Limit.Should().Be(5);
        d.Data.Logged.Should().HaveCount(2, "the data layer logs its own reads");
    }
}
