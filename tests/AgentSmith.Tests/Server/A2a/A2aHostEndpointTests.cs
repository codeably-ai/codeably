using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Nodes;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Tests.Server.Auth;
using AgentSmith.Tests.TestHelpers;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using static AgentSmith.Tests.Server.Auth.ProjectScopeAuthorityFixture;

namespace AgentSmith.Tests.Server.A2a;

/// <summary>
/// 2026-12-15-4d80a: A2A over the real composition on an enforcing server — the card is served anonymously at the
/// well-known path and under /api, /api/a2a needs a credential and opens a conversation on the caller's project, and
/// with A2A off both answer 404, to a signed-in caller too.
/// </summary>
[Trait("TestProcess", "env-1")]
[Collection(EnvVarCollection.Name)]
public sealed class A2aHostEndpointTests(A2aFixture fixture) : IClassFixture<A2aFixture>
{
    [Theory]
    [InlineData("/.well-known/agent-card.json")]
    [InlineData("/api/a2a/agent-card.json")]
    public async Task Card_IsServedAnonymously(string path)
    {
        var answer = await fixture.Server.Client.GetAsync(path);

        answer.StatusCode.Should().Be(HttpStatusCode.OK);
        var card = JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
        card["supportedInterfaces"]![0]!["url"]!.GetValue<string>().Should().Be($"{A2aFixture.DashboardUrl}/api/a2a");
    }

    [Fact]
    public async Task Endpoint_WithoutACredential_IsRefused() =>
        (await PostAsync(null, "GetTask", new { id = "d-1" })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Endpoint_SendMessage_OpensAConversationOnTheProject()
    {
        var answer = await PostAsync(Bearer(AlphaTeam), "SendMessage", new
        {
            message = new { messageId = "m1", role = "ROLE_USER", parts = new[] { new { text = "a widget" } } },
            metadata = new { project = "alpha" },
        });

        var body = JsonNode.Parse(await answer.Content.ReadAsStringAsync())!;
        var id = body["result"]?["task"]?["id"]?.GetValue<string>();
        id.Should().MatchRegex("^d-[0-9a-f]{16}$", body.ToJsonString());
        (await TestWaits.ReachedAsync(async () => await OpenSessionProjectAsync(id!) == "alpha"))
            .Should().BeTrue("the first message opened a conversation in alpha on the task's id");
    }

    [Fact]
    public async Task Disabled_TheCardAndTheEndpointAnswer404()
    {
        fixture.Enabled = false;
        try
        {
            (await fixture.Server.Client.GetAsync("/.well-known/agent-card.json")).StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await PostAsync(Bearer(AlphaTeam), "GetTask", new { id = "d-1" })).StatusCode.Should().Be(HttpStatusCode.NotFound);
        }
        finally
        {
            fixture.Enabled = true;
        }
    }

    private Task<HttpResponseMessage> PostAsync(string? bearer, string method, object parameters)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/a2a")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", id = 1, method, @params = parameters }),
        };
        request.Headers.Add("A2A-Version", "1.0");
        if (bearer is not null) request.Headers.Authorization = new("Bearer", bearer);
        return fixture.Server.Client.SendAsync(request);
    }

    private async Task<string?> OpenSessionProjectAsync(string thread)
    {
        string? project = null;
        await fixture.SeedAsync(async db => project = await db.Set<SpecDialogSession>().AsNoTracking()
            .Where(s => s.ThreadId == thread && s.IsOpen).Select(s => s.Project).FirstOrDefaultAsync());
        return project;
    }

    private string Bearer(string group) =>
        fixture.Issuer.Token(AuthorityFixture.Audience, extra: [new Claim("groups", group)], subject: $"{group}-person");
}
