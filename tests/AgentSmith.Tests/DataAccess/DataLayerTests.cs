using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.DataAccess;

/// <summary>2026-12-20-7534c: the data layer's rules in their order — assigned, technical, approved, slice, operators,
/// masked columns, row limit — each refusal naming the rule, the value and the key; masked values for agents only; a
/// refused query never reaches the connector.</summary>
public sealed class DataLayerTests
{
    private static DataQuery Orders(params string[] columns) => new("public.orders", columns.Length == 0 ? null : columns);

    [Fact]
    public async Task DataLayer_ColumnOutsideSlice_IsRefusedNamingIt()
    {
        var d = new DataLayerDoubles();

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders("id", "password"), DataLayerDoubles.Agent(), default);

        answer.Kind.Should().Be(DataRefusalKind.Invalid);
        answer.Refusal.Should().Contain("'password'").And.Contain("mcp_servers.shop.slice");
        d.Sent.Should().BeNull("a refused query never reaches the source");
    }

    [Fact]
    public async Task DataLayer_TableOutsideSlice_IsRefused()
    {
        var d = new DataLayerDoubles();

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, new DataQuery("public.users"), DataLayerDoubles.App(), default);

        answer.Refusal.Should().Contain("'public.users'");
        d.Sent.Should().BeNull();
    }

    [Fact]
    public async Task DataLayer_AgentFilterOnMaskedColumn_IsRefused()
    {
        var d = new DataLayerDoubles();
        var filter = new DataFilter("email", "like", JsonSerializer.SerializeToElement("a%"));
        var order = new DataOrder("email");

        var filtered = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders() with { Filters = [filter] }, DataLayerDoubles.Agent(), default);
        var ordered = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders() with { OrderBy = [order] }, DataLayerDoubles.Agent(), default);
        var app = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders() with { Filters = [filter] }, DataLayerDoubles.App(), default);

        filtered.Refusal.Should().Contain("masked");
        ordered.Refusal.Should().Contain("masked");
        app.IsAnswered.Should().BeTrue("an app's rows reach no model, so it may filter on the column");
    }

    [Fact]
    public async Task DataLayer_AgentRead_MasksMaskedValues_AppReadDoesNot()
    {
        var d = new DataLayerDoubles();

        var agent = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.Agent(), default);
        var app = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.App(), default);

        agent.Value!.Rows[0].Should().Equal(1L, "Ann", "***");
        app.Value!.Rows[0].Should().Equal(1L, "Ann", "ann@example.test");
    }

    [Fact]
    public async Task DataLayer_AgentLimitOverRowLimit_IsRefusedNamingKey()
    {
        var d = new DataLayerDoubles();

        var global = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders() with { Limit = 201 }, DataLayerDoubles.Agent(), default);
        d.Entity = d.Entity with { AgentRowLimit = 10 };
        var own = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders() with { Limit = 11 }, DataLayerDoubles.Agent(), default);
        var app = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders() with { Limit = 1001 }, DataLayerDoubles.App(), default);

        global.Refusal.Should().Contain("201").And.Contain("data_layer.agent_row_limit").And.Contain("model context");
        own.Refusal.Should().Contain("mcp_servers.shop.agent_row_limit");
        app.Refusal.Should().Contain("data_layer.app_max_rows");
        d.Sent.Should().BeNull();
    }

    [Fact]
    public async Task DataLayer_NoLimit_ReadsAtMostTheCallersLimit()
    {
        var d = new DataLayerDoubles();

        await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.Agent(), default);

        d.Sent!.Limit.Should().Be(200);
    }

    [Fact]
    public async Task DataLayer_AppCaller_ProjectConnection_IsRefused()
    {
        var d = new DataLayerDoubles(pocConnections: []);

        var app = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.App(), default);
        var agentInProject = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.Agent(poc: null, project: "acme"), default);

        app.Kind.Should().Be(DataRefusalKind.Forbidden);
        app.Refusal.Should().Contain("not assigned to PoC 7");
        agentInProject.IsAnswered.Should().BeTrue("a project's assignment serves agents in runs");
    }

    [Fact]
    public async Task DataLayer_UnapprovedAgent_IsRefused()
    {
        var d = new DataLayerDoubles();

        var other = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.Agent(agentId: "stranger") with { AgentProvider = "openai" }, default);
        d.Entity = d.Entity with { ApprovedAgents = [] };
        var none = await d.Layer().DescribeAsync(DataLayerDoubles.Connection, DataLayerDoubles.Agent(), default);

        other.Refusal.Should().Contain("approved_agents");
        none.Kind.Should().Be(DataRefusalKind.Forbidden, "an empty approval list approves no agent");
    }

    [Fact]
    public async Task DataLayer_ProviderApproval_Admits()
    {
        var d = new DataLayerDoubles();
        d.Entity = d.Entity with { ApprovedAgents = ["claude"] };

        (await d.Layer().DescribeAsync(DataLayerDoubles.Connection, DataLayerDoubles.Agent(agentId: "other"), default)).IsAnswered.Should().BeTrue();
    }

    [Fact]
    public async Task DataLayer_DelegatedConnection_IsRefused()
    {
        var d = new DataLayerDoubles();
        d.Entity = d.Entity with { Mode = ConnectionModes.Delegated };

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.App(), default);

        answer.Refusal.Should().Contain("delegated ones of type mail");
    }

    [Fact]
    public async Task DataLayer_UnknownOperator_IsRefused()
    {
        var d = new DataLayerDoubles();
        var filter = new DataFilter("id", "; drop", JsonSerializer.SerializeToElement(1));

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders() with { Filters = [filter] }, DataLayerDoubles.App(), default);

        answer.Refusal.Should().Contain("is not one of");
        d.Sent.Should().BeNull();
    }

    [Fact]
    public async Task DataLayer_Describe_MarksMaskedColumns()
    {
        var d = new DataLayerDoubles();

        var tables = (await d.Layer().DescribeAsync(DataLayerDoubles.Connection, DataLayerDoubles.Agent(), default)).Value!;

        tables.Should().ContainSingle().Which.Columns.Should().Equal(new DataColumn("id"), new DataColumn("customer"), new DataColumn("email", true));
    }

    [Fact]
    public async Task DataLayer_SourceFails_AnswersFailedNamingConnection()
    {
        var d = new DataLayerDoubles();
        d.Connector.Setup(c => c.QueryAsync(It.IsAny<McpServerEntity>(), It.IsAny<CheckedDataQuery>(), It.IsAny<DataSourceCall>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DataSourceException("Connection 'shop' did not answer: timeout."));

        var answer = await d.Layer().QueryAsync(DataLayerDoubles.Connection, Orders(), DataLayerDoubles.App(), default);

        answer.Kind.Should().Be(DataRefusalKind.Failed);
        answer.Refusal.Should().Contain("'shop'");
    }
}
