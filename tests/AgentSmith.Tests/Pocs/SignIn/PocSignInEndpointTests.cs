using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AgentSmith.Application.Services.Pocs.SignIn;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Pocs.SignIn;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.Server.Auth.PersonalTokens;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.Pocs.SignIn;

/// <summary>
/// 2026-12-20-7534a, over HTTP on an enforcing server: a signed-in person asks for a code for a PoC their mode admits and is
/// sent to the PoC's own callback; the PoC's guard, proving itself with its key, exchanges the code once, for its own state.
/// A return to another host, a personal token, a non-maker on a named PoC and a code used twice or for another state are
/// refused; only pocs.admin makes a PoC public, which queues an apply run; the code route notes nobody.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class PocSignInEndpointTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private const string State = "state-from-the-guard-0001";
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task PocSignInCode_AMaker_IsSentToThePocsCallback_AndTheGuardExchangesTheCodeOnce()
    {
        var poc = await SeedAsync("si-happy");

        var code = await CodeAsync(Ann, poc.Id, "/orders?x=1");

        code.StatusCode.Should().Be(HttpStatusCode.OK, await code.Content.ReadAsStringAsync());
        var redirect = new Uri((await Json(code)).GetProperty("redirect").GetString()!);
        redirect.GetLeftPart(UriPartial.Path).Should().Be("https://si-happy.poc.example.internal/__codeably/callback");
        var query = System.Web.HttpUtility.ParseQueryString(redirect.Query);
        (query["state"], query["return"]).Should().Be((State, "/orders?x=1"));
        var guard = await GuardPasswordAsync(poc.Id);

        var first = await ExchangeAsync(poc.Id, guard, query["code"]!, State);
        var again = await ExchangeAsync(poc.Id, guard, query["code"]!, State);

        first.StatusCode.Should().Be(HttpStatusCode.OK, await first.Content.ReadAsStringAsync());
        (await Json(first)).GetProperty("user").GetProperty("id").GetString().Should().Be("ann-person");
        again.StatusCode.Should().Be(HttpStatusCode.BadRequest, "PocSignInExchange_CodeUsedTwice_Refused");
    }

    [Fact]
    public async Task PocSignInExchange_StateDiffers_Refused_AndTheCodeIsSpent()
    {
        var poc = await SeedAsync("si-state");
        var code = await CodeOfAsync(Ann, poc.Id);
        var guard = await GuardPasswordAsync(poc.Id);

        var other = await ExchangeAsync(poc.Id, guard, code, "another-state-0000000");
        var right = await ExchangeAsync(poc.Id, guard, code, State);

        other.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        right.StatusCode.Should().Be(HttpStatusCode.BadRequest, "the first exchange took the code whatever its outcome");
    }

    [Fact]
    public async Task PocSignInExchange_AnotherPocsGuardOrNoProof_Refused()
    {
        var poc = await SeedAsync("si-mine");
        var stranger = await SeedAsync("si-theirs");
        var code = await CodeOfAsync(Ann, poc.Id);

        var unproven = await ExchangeAsync(poc.Id, "not-the-password", code, State);
        var foreign = await ExchangeAsync(stranger.Id, await GuardPasswordAsync(stranger.Id), code, State);

        unproven.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        foreign.StatusCode.Should().Be(HttpStatusCode.BadRequest, "a code belongs to the PoC it was issued for");
    }

    [Theory]
    [InlineData("https://elsewhere.example.test/")]
    [InlineData("//elsewhere.example.test/")]
    [InlineData("/\\elsewhere.example.test/")]
    [InlineData("https://user@si-host.poc.example.internal/")]
    public async Task PocSignInCode_ReturnOtherHost_Refused(string back)
    {
        var poc = await SeedAsync($"si-host-{Math.Abs(back.GetHashCode(StringComparison.Ordinal)) % 100000}");

        var refused = await CodeAsync(Ann, poc.Id, back);

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PocSignInCode_ABadState_Refused()
    {
        var poc = await SeedAsync("si-bad-state");

        var refused = await _client.CallAsync(Ann, HttpMethod.Post, "/api/poc-sign-in/code", new { poc = poc.Id, state = "short", @return = "/" });

        refused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PocSignInAdmission_NamedNonMaker_Refused_Tenant_Admitted()
    {
        var poc = await SeedAsync("si-named");

        var refused = await CodeAsync(Bob, poc.Id, "/");
        var changed = await _client.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/sign-in-mode", new { mode = PocSignInModes.Tenant });
        var admitted = await CodeAsync(Bob, poc.Id, "/");

        refused.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        changed.StatusCode.Should().Be(HttpStatusCode.OK, await changed.Content.ReadAsStringAsync());
        (await Json(changed)).GetProperty("runId").ValueKind.Should().Be(JsonValueKind.Null, "named to tenant renders the same guard");
        admitted.StatusCode.Should().Be(HttpStatusCode.OK, await admitted.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PocSignInMode_ToPublic_QueuesApply_OnlyForAnAdmin()
    {
        var poc = await SeedAsync("si-public");

        var owner = await _client.CallAsync(Ann, HttpMethod.Put, $"/api/pocs/{poc.Id}/sign-in-mode", new { mode = PocSignInModes.Public });
        var admin = await _client.CallAsync(Admins, HttpMethod.Put, $"/api/pocs/{poc.Id}/sign-in-mode", new { mode = PocSignInModes.Public });

        owner.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        admin.StatusCode.Should().Be(HttpStatusCode.OK, await admin.Content.ReadAsStringAsync());
        var answer = await Json(admin);
        answer.GetProperty("mode").GetString().Should().Be(PocSignInModes.Public);
        answer.GetProperty("runId").GetString().Should().NotBeNullOrEmpty(answer.ToString());
        (await Row(poc.Id)).SignInMode.Should().Be(PocSignInModes.Public);
    }

    [Fact]
    public async Task PocSignInCode_PersonalToken_Refused()
    {
        var poc = await SeedAsync("si-pat");
        var token = PersonalTokenScopeTests.Token(new RoleMappingConfig(), "read", ["poc"]);
        await using var scope = fixture.Server.Services.CreateAsyncScope();

        var (answer, refusal) = await scope.ServiceProvider.GetRequiredService<PocSignInCodes>()
            .IssueAsync(token, new PocSignInCodeRequest(poc.Id, State, "/"), default);

        answer.Should().BeNull();
        refusal!.Status.Should().Be(403);
        refusal.Reason.Should().Contain("personal access token");
    }

    [Fact]
    public void PocSignInCode_Caller_NotNoted_TheRouteCarriesTheMark()
    {
        var routes = fixture.Server.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

        routes.Single(r => r.RoutePattern.RawText == "/api/poc-sign-in/code").Metadata.GetMetadata<UnnotedCaller>().Should().NotBeNull();
        routes.Single(r => r.RoutePattern.RawText == "/api/poc-sign-in/exchange").Metadata.GetMetadata<UnnotedCaller>().Should().BeNull();
    }

    private async Task<string> CodeOfAsync(string group, long pocId)
    {
        var code = await CodeAsync(group, pocId, "/");
        code.StatusCode.Should().Be(HttpStatusCode.OK, await code.Content.ReadAsStringAsync());
        var redirect = new Uri((await Json(code)).GetProperty("redirect").GetString()!);
        return System.Web.HttpUtility.ParseQueryString(redirect.Query)["code"]!;
    }

    private Task<HttpResponseMessage> CodeAsync(string group, long pocId, string back) =>
        _client.CallAsync(group, HttpMethod.Post, "/api/poc-sign-in/code", new Dictionary<string, object> { ["poc"] = pocId, ["state"] = State, ["return"] = back });

    private Task<HttpResponseMessage> ExchangeAsync(long pocId, string password, string code, string state)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/poc-sign-in/exchange") { Content = JsonContent.Create(new { code, state }) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{pocId}:{password}")));
        return fixture.Server.Client.SendAsync(request);
    }

    private async Task<string> GuardPasswordAsync(long pocId)
    {
        await using var scope = fixture.Server.Services.CreateAsyncScope();
        var (key, _, refusal) = await scope.ServiceProvider.GetRequiredService<PocGuardKeyStore>().EnsureAsync(pocId, string.Empty, default);
        key.Should().NotBeNull(refusal);
        return new PocGuardKeys().ExchangePassword(key!);
    }

    private Task<Poc> SeedAsync(string name) => _client.ReadAsync(db => PocRows.AddAsync(db, PocRows.Poc(name, "poc-ann")));

    private Task<Poc> Row(long id) => _client.ReadAsync(db => db.Set<Poc>().AsNoTracking().SingleAsync(p => p.Id == id));

    private static async Task<JsonElement> Json(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
