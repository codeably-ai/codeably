using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using AgentSmith.Contracts.Data;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Extensions;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Connections.Requests;
using AgentSmith.Tests.Pocs;
using AgentSmith.Tests.Pocs.Variables;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Moq;
using static AgentSmith.Tests.Pocs.PocsAuthorityFixture;

namespace AgentSmith.Tests.DataAccess.Requests;

/// <summary>2026-12-21-09b1b, on an enforcing SQLite-backed server: the admin inbox is connections.write; asking is the
/// browser's (a personal token is refused), and the answer to an ask is the same 202 whatever became of it.</summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class ConnectionRequestEndpointsTests(PocVariablesFixture fixture) : IClassFixture<PocVariablesFixture>
{
    private readonly PocImportClient _client = new(fixture);

    [Fact]
    public async Task ConnectionRequestEndpoints_WithoutConnectionsWrite_403()
    {
        await SeedAsync("ann-person");

        (await _client.CallAsync(Ann, HttpMethod.Get, "/api/connections/requests")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _client.CallAsync(Ann, HttpMethod.Post, "/api/connections/requests/1/done", new { note = "x" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var inbox = await _client.CallAsync(Admins, HttpMethod.Get, "/api/connections/requests");
        inbox.StatusCode.Should().Be(HttpStatusCode.OK);
        (await inbox.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("open").GetInt32().Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task ConnectionRequestEndpoints_Ask_SameAnswerWhateverBecameOfIt()
    {
        var answer = await _client.CallAsync(Ann, HttpMethod.Post, "/api/identity/connections/no-such-connection/requests", new { poc = 1 });

        answer.StatusCode.Should().Be(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task ConnectionRequestEndpoints_Pat_CannotAsk()
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "ann-person"), new Claim(PersonalTokenClaims.TokenId, "pat-1")], PersonalTokenClaims.Scheme)),
        };

        var result = await ConnectionRequestEndpoints.AskAsync("mailbox", new ConnectionAccessAsk(1), http, null!, default);

        result.Should().BeAssignableTo<IStatusCodeHttpResult>().Which.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    private Task SeedAsync(string principal) => _client.ReadAsync(async db =>
    {
        db.Add(new ConnectionAccessRequest
        {
            Connection = "mailbox", Mailbox = "support@example.test", Principal = principal, Name = "Ann", PocId = 1,
            Steps = "Connect-ExchangeOnline", State = ConnectionAccessRequestStates.Open, AtTicks = 1,
        });
        return await db.SaveChangesAsync();
    });
}
