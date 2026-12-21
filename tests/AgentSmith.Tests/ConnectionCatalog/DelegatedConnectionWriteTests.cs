using System.Net;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.ConnectionCatalog.ConnectionRoutesFixture;

namespace AgentSmith.Tests.ConnectionCatalog;

/// <summary>2026-12-20-7534d, over HTTP on an enforcing server whose authority is not Microsoft Entra: a delegated mail
/// connection is refused on write, naming the key; a mail connection that is not delegated is refused naming its mode.</summary>
[Trait("TestProcess", "env-2")]
[Collection(EnvVarCollection.Name)]
public sealed class DelegatedConnectionWriteTests(ConnectionRoutesFixture fixture) : IClassFixture<ConnectionRoutesFixture>
{
    [Fact]
    public async Task DelegatedConnectionWrite_NonEntraAuthority_RefusedNamingTheKey()
    {
        var answer = await fixture.CallAsync(Admins, HttpMethod.Post, "/api/config/mcp-servers", new
        {
            id = "support-mail", transport = string.Empty, type = "mail", mode = "delegated", clientId = "client-1", authSecret = "MAIL_SECRET",
        });

        answer.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).Should().Contain("auth.authority");
        fixture.Store.GetMcpServers().Should().NotContain(c => c.Id == "support-mail");
    }

    [Fact]
    public async Task DelegatedConnectionWrite_TechnicalMail_RefusedNamingTheMode()
    {
        var answer = await fixture.CallAsync(Admins, HttpMethod.Post, "/api/config/mcp-servers", new
        {
            id = "tech-mail", transport = string.Empty, type = "mail", mode = "technical",
        });

        answer.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await answer.Content.ReadAsStringAsync()).Should().Contain("mcp_servers.tech-mail.mode");
    }
}
