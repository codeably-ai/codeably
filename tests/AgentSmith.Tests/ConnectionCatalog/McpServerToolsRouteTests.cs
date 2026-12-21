using System.Net;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.ConnectionCatalog.ConnectionRoutesFixture;

namespace AgentSmith.Tests.ConnectionCatalog;

/// <summary>
/// 2026-12-20-7534g: the studio's "Load tools" route reads a connection's tool list, so it needs connections.write — a
/// configurer without it is refused — and it answers only for an MCP connection.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(EnvVarCollection.Name)]
public sealed class McpServerToolsRouteTests(ConnectionRoutesFixture fixture) : IClassFixture<ConnectionRoutesFixture>
{
    [Fact]
    public async Task McpServerToolsRoute_WithoutConnectionsWrite_Returns403()
    {
        fixture.Connection("tools-db", Admins);

        var refused = await fixture.CallAsync(Configurers, HttpMethod.Get, "/api/config/mcp-servers/tools-db/tools");
        var maker = await fixture.CallAsync(Ann, HttpMethod.Get, "/api/config/mcp-servers/tools-db/tools");

        (refused.StatusCode, maker.StatusCode).Should().Be((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden));
    }

    [Fact]
    public async Task McpServerToolsRoute_DatabaseConnection_Returns400_UnknownReturns404()
    {
        fixture.Connection("tools-sql", Admins);

        var database = await fixture.CallAsync(Admins, HttpMethod.Get, "/api/config/mcp-servers/tools-sql/tools");
        var unknown = await fixture.CallAsync(Admins, HttpMethod.Get, "/api/config/mcp-servers/no-such/tools");

        database.StatusCode.Should().Be(HttpStatusCode.BadRequest, await database.Content.ReadAsStringAsync());
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
