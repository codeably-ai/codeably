using System.Net;
using System.Text.Json;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.ConnectionCatalog.ConnectionRoutesFixture;

namespace AgentSmith.Tests.ConnectionCatalog;

/// <summary>
/// 2026-12-20-7534b, over HTTP on an enforcing server: a project binding carrying connections.assign replaces its
/// project's connections; a PoC maker gives their PoC their own connections but not another owner's; a global reader who
/// is no maker is refused; a project write adding another owner's connection is refused; a connection a PoC holds is not
/// deleted, the refusal naming the PoC; the studio's connection writes need connections.write and fill in the creator.
/// </summary>
[Trait("TestProcess", "env-2")]
[Collection(EnvVarCollection.Name)]
public sealed class ConnectionRouteTests(ConnectionRoutesFixture fixture) : IClassFixture<ConnectionRoutesFixture>
{
    [Fact]
    public async Task ProjectConnectionsRoute_ProjectBindingWithAssign_ReplacesList()
    {
        await fixture.AlphaAsync();
        fixture.Connection("orders-db", Admins);

        var put = await fixture.CallAsync(Admins, HttpMethod.Put, "/api/projects/alpha/connections", new { connections = new[] { "orders-db" } });
        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());
        var cleared = await fixture.CallAsync(AlphaAssigners, HttpMethod.Put, "/api/projects/alpha/connections", new { connections = Array.Empty<string>() });

        cleared.StatusCode.Should().Be(HttpStatusCode.OK, await cleared.Content.ReadAsStringAsync());
        fixture.Store.GetProjects().Single(p => p.Id == "alpha").McpServers.Should().BeEmpty();
        var readd = await fixture.CallAsync(AlphaAssigners, HttpMethod.Put, "/api/projects/alpha/connections", new { connections = new[] { "orders-db" } });
        readd.StatusCode.Should().Be(HttpStatusCode.Forbidden, "the binding holds assign, and orders-db is not the assigner's");
        (await fixture.CallAsync(AlphaAssigners, HttpMethod.Get, "/api/projects/poc-ann/connections")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "the binding reaches alpha only");
        fixture.Store.GetChanges().Should().Contain(c => c.EntityId == "alpha" && c.Actor.StartsWith(AlphaAssigners, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PocConnectionsRoute_OwnConnection_IsAssigned_OtherOwnersConnection_Returns403()
    {
        var poc = await fixture.PocAsync("conn-own");
        fixture.Connection("ann-sheet", Ann);
        fixture.Connection("bob-sheet", Bob);

        var own = await fixture.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/connections", new { connections = new[] { "ann-sheet" } });
        var others = await fixture.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/connections", new { connections = new[] { "ann-sheet", "bob-sheet" } });

        own.StatusCode.Should().Be(HttpStatusCode.OK, await own.Content.ReadAsStringAsync());
        var list = JsonDocument.Parse(await own.Content.ReadAsStringAsync()).RootElement.GetProperty("connections").EnumerateArray().ToList();
        list.Should().ContainSingle(c => c.GetProperty("name").GetString() == "ann-sheet" && c.GetProperty("assigned").GetBoolean());
        list.Should().NotContain(c => c.GetProperty("name").GetString() == "bob-sheet", "ann may not assign it and it is not assigned");
        (await own.Content.ReadAsStringAsync()).Should().NotContain("https://mcp.example.internal");
        others.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await others.Content.ReadAsStringAsync()).Should().Contain("'bob-sheet'");
    }

    [Fact]
    public async Task PocConnectionsRoute_OtherOwnersConnection_Returns403()
    {
        var poc = await fixture.PocAsync("conn-other");
        fixture.Connection("bob-sheet", Bob);

        var put = await fixture.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/connections", new { connections = new[] { "bob-sheet" } });

        put.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task PocConnectionsRoute_GlobalReaderNotMaker_Returns403()
    {
        var poc = await fixture.PocAsync("conn-reader");

        var get = await fixture.CallAsync(Operators, HttpMethod.Get, $"/api/pocs/{poc.Id}/connections");
        var put = await fixture.CallAsync(Operators, HttpMethod.Put, $"/api/pocs/{poc.Id}/connections", new { connections = Array.Empty<string>() });

        (get.StatusCode, put.StatusCode).Should().Be((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden));
        (await fixture.CallAsync(Bob, HttpMethod.Get, $"/api/pocs/{poc.Id}/connections")).StatusCode
            .Should().Be(HttpStatusCode.NotFound, "a PoC maker of another PoC does not reach this one");
    }

    [Fact]
    public async Task ProjectWrite_AddsOtherOwnersConnection_IsRefused()
    {
        await fixture.AlphaAsync();
        fixture.Connection("bob-sheet", Bob);
        var alpha = fixture.Store.GetProjects().Single(p => p.Id == "alpha");

        var put = await fixture.CallAsync(Configurers, HttpMethod.Put, "/api/config/projects/alpha", alpha with { McpServers = ["bob-sheet"] });

        put.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await put.Content.ReadAsStringAsync()).Should().Contain("'bob-sheet'").And.Contain("connections.write");
    }

    [Fact]
    public async Task DeleteMcpServer_HeldByPoc_IsRefusedNamingThePoc()
    {
        var poc = await fixture.PocAsync("conn-held");
        fixture.Connection("held-sheet", Ann);
        (await fixture.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/connections", new { connections = new[] { "held-sheet" } }))
            .EnsureSuccessStatusCode();

        var delete = await fixture.CallAsync(Admins, HttpMethod.Delete, "/api/config/mcp-servers/held-sheet");

        delete.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await delete.Content.ReadAsStringAsync()).Should().Contain("'conn-held'");
        fixture.Store.GetMcpServers().Should().Contain(c => c.Id == "held-sheet");
    }

    [Fact]
    public async Task StudioConnectionWrite_NeedsConnectionsWrite_AndOwnsTheCreator()
    {
        var refused = await fixture.CallAsync(Configurers, HttpMethod.Post, "/api/config/mcp-servers", new { id = "cfg-made", transport = "http" });
        var made = await fixture.CallAsync(Admins, HttpMethod.Post, "/api/config/mcp-servers", new { id = "admin-made", transport = "http" });

        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        made.StatusCode.Should().Be(HttpStatusCode.OK, await made.Content.ReadAsStringAsync());
        fixture.Store.GetMcpServers().Single(c => c.Id == "admin-made").Owner!.Principal.Should().Be($"{Admins}-person");
    }

    [Fact]
    public async Task PocConnectionFrames_AssignedTechnical_ReadsOwnersFrame()
    {
        var poc = await fixture.PocAsync("conn-frames");
        fixture.Connection("ann-frames", Ann);
        var put = await fixture.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/connections", new { connections = new[] { "ann-frames" } });
        put.StatusCode.Should().Be(HttpStatusCode.OK, await put.Content.ReadAsStringAsync());

        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var frames = await scope.ServiceProvider.GetRequiredService<AgentSmith.Contracts.Pocs.IPocConnectionFrames>().TechnicalAsync(poc.Id, default);

        frames.Should().ContainSingle(f => f.Name == "ann-frames", "the PoC's audience is held to the connection its maker gave it");
    }
}
