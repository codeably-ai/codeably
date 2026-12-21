using System.Net;
using System.Text.Json;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.Audience;

/// <summary>
/// 2026-12-20-7534e, over HTTP on an enforcing server: the Audience routes are a PoC's makers' — anyone else, a listed viewer
/// included, gets the empty 404, so nobody lists themselves. A refused person's access request is stored once while open and
/// only for a named PoC that refuses them; every case answers the same 202. A maker accepts it and the person is let in.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocAudienceEndpointTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task PocAudienceEndpoints_NonMaker_404()
    {
        var poc = await SeedAsync("ae-nonmaker");
        await _client.ReadAsync(db => PocAudienceAdmissionTests.AddViewerAsync(db, new PocViewer { PocId = poc.Id, Principal = "bob-person", Name = "Bob" }));

        var read = await _client.CallAsync(Bob, HttpMethod.Get, $"/api/pocs/{poc.Id}/audience");
        var self = await _client.CallAsync(Bob, HttpMethod.Post, $"/api/pocs/{poc.Id}/audience/viewers", new { email = "bob@example.com" });
        var owner = await _client.CallAsync(Ann, HttpMethod.Get, $"/api/pocs/{poc.Id}/audience");

        read.StatusCode.Should().Be(HttpStatusCode.NotFound);
        self.StatusCode.Should().Be(HttpStatusCode.NotFound, "a viewer cannot add themselves or anyone");
        owner.StatusCode.Should().Be(HttpStatusCode.OK, await owner.Content.ReadAsStringAsync());
        var view = await Json(owner);
        view.GetProperty("viewers").GetArrayLength().Should().Be(1);
        view.GetProperty("notice").GetProperty("needed").GetBoolean().Should().BeFalse("no technical connection is assigned");
        view.GetProperty("sessionHours").GetInt32().Should().Be(8);
    }

    [Fact]
    public async Task PocAudienceEndpoints_ABadEmail_Refused_AndConfirmWithoutAConnection_Conflicts()
    {
        var poc = await SeedAsync("ae-bad");

        var bad = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/audience/viewers", new { email = "not an email" });
        var confirm = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/audience/confirm", new { token = "x" });

        bad.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        confirm.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task PocAccessRequests_SecondOpen_Refused()
    {
        var poc = await SeedAsync("ae-twice");

        var first = await AskAsync(Bob, poc.Id);
        var second = await AskAsync(Bob, poc.Id);

        (first.StatusCode, second.StatusCode).Should().Be((HttpStatusCode.Accepted, HttpStatusCode.Accepted));
        (await OpenAsync(poc.Id)).Should().ContainSingle().Which.Principal.Should().Be("bob-person");
    }

    [Fact]
    public async Task PocAccessRequests_TenantPoc_SameAnswer()
    {
        var tenant = await SeedAsync("ae-tenant", PocSignInModes.Tenant);
        var named = await SeedAsync("ae-maker");

        var asked = await AskAsync(Bob, tenant.Id);
        var maker = await AskAsync(Ann, named.Id);
        var missing = await AskAsync(Bob, 987654);

        new[] { asked.StatusCode, maker.StatusCode, missing.StatusCode }.Should().AllBeEquivalentTo(HttpStatusCode.Accepted);
        (await asked.Content.ReadAsStringAsync()).Should().Be(await missing.Content.ReadAsStringAsync());
        (await OpenAsync(tenant.Id)).Should().BeEmpty();
        (await OpenAsync(named.Id)).Should().BeEmpty("a maker is admitted, so there is nothing to request");
    }

    [Fact]
    public async Task PocAccessRequests_Accepted_LetsThePersonIn()
    {
        var poc = await SeedAsync("ae-accept");
        await AskAsync(Bob, poc.Id);
        var request = (await OpenAsync(poc.Id)).Single();

        var accepted = await _client.CallAsync(Ann, HttpMethod.Post, $"/api/pocs/{poc.Id}/audience/requests/{request.Id}/accept");
        var code = await _client.CallAsync(Bob, HttpMethod.Post, "/api/poc-sign-in/code",
            new Dictionary<string, object> { ["poc"] = poc.Id, ["state"] = "state-from-the-guard-0001", ["return"] = "/" });

        accepted.StatusCode.Should().Be(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync());
        (await Json(accepted)).GetProperty("requests").GetArrayLength().Should().Be(0);
        code.StatusCode.Should().Be(HttpStatusCode.OK, await code.Content.ReadAsStringAsync());
    }

    [Fact]
    public void PocAccessRequests_Caller_NotNoted_TheRouteCarriesTheMark() =>
        fixture.Server.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Single(r => r.RoutePattern.RawText == "/api/poc-sign-in/access-requests").Metadata.GetMetadata<UnnotedCaller>().Should().NotBeNull();

    private Task<HttpResponseMessage> AskAsync(string group, long pocId) =>
        _client.CallAsync(group, HttpMethod.Post, "/api/poc-sign-in/access-requests", new { poc = pocId });

    private Task<List<PocAccessRequest>> OpenAsync(long pocId) => _client.ReadAsync(db =>
        db.Set<PocAccessRequest>().AsNoTracking().Where(r => r.PocId == pocId && r.State == PocAccessRequestStates.Open).ToListAsync());

    private Task<Poc> SeedAsync(string name, string mode = PocSignInModes.Named)
    {
        var poc = PocRows.Poc(name, "poc-ann");
        poc.SignInMode = mode;
        return _client.ReadAsync(db => PocRows.AddAsync(db, poc));
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
