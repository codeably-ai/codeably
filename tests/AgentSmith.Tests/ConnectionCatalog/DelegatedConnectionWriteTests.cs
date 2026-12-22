using System.Net;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using static AgentSmith.Tests.ConnectionCatalog.ConnectionRoutesFixture;

namespace AgentSmith.Tests.ConnectionCatalog;

/// <summary>2026-12-20-7534d, over HTTP on an enforcing server whose authority is not Microsoft Entra: a delegated mail
/// connection is refused on write, naming the key. 2026-12-21-09b1a: a technical mail connection is refused there too, naming
/// the authority: its app-only token is issued by the installation's Entra tenant.</summary>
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
    public async Task DelegatedConnectionWrite_TechnicalMail_NonEntraAuthority_RefusedNamingTheAuthority()
    {
        var answer = await fixture.CallAsync(Admins, HttpMethod.Post, "/api/config/mcp-servers", new
        {
            id = "tech-mail", transport = string.Empty, type = "mail", mode = "technical", clientId = "mail-reader", authSecret = "MAIL_SECRET",
            mailbox = "support@example.test", probeMailbox = "ceo@example.test",
        });

        answer.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await answer.Content.ReadAsStringAsync()).Should().Contain("auth.authority");
        fixture.Store.GetMcpServers().Should().NotContain(c => c.Id == "tech-mail");
    }
}
