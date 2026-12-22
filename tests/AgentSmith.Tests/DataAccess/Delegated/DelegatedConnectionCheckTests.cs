using AgentSmith.Application.Services.Data;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using FluentAssertions;

namespace AgentSmith.Tests.DataAccess.Delegated;

/// <summary>2026-12-20-7534d: a delegated connection works only with a Microsoft Entra authority and a client_id that is
/// the audience of the installation's tokens (equal, or api://client_id); every refusal names its key.</summary>
public sealed class DelegatedConnectionCheckTests
{
    private const string Entra = "https://login.microsoftonline.com/tenant-1/v2.0";

    [Fact]
    public void DelegatedConnection_ClientNotAudience_Refused() =>
        Check(Entra, "another-client").Refusal(DelegatedRig.MailConnection()).Should().Contain("auth.audience").And.Contain("client-1");

    [Fact]
    public void DelegatedConnection_ApiUriAudience_Admitted()
    {
        var check = Check("https://sts.windows.net/tenant-1/", "api://client-1");

        check.Refusal(DelegatedRig.MailConnection()).Should().BeNull();
        check.Tenant().Should().Be("tenant-1");
    }

    [Fact]
    public void DelegatedConnection_KeycloakAuthority_Refused() =>
        Check("https://keycloak.example.test/realms/acme", "client-1").Refusal(DelegatedRig.MailConnection())
            .Should().Contain("auth.authority").And.Contain("Entra");

    [Fact]
    public void DelegatedConnection_EmptyAudience_Refused() =>
        Check(Entra, null).Refusal(DelegatedRig.MailConnection()).Should().Contain("auth.audience");

    [Fact]
    public void DelegatedConnection_NotMailOrNoSecret_RefusedNamingKey()
    {
        var check = Check(Entra, "client-1");

        check.Refusal(DelegatedRig.MailConnection() with { Type = ConnectionTypes.Database }).Should().Contain("mcp_servers.mailbox.mode");
        check.Refusal(DelegatedRig.MailConnection() with { AuthSecret = null }).Should().Contain("mcp_servers.mailbox.auth");
        check.Refusal(DelegatedRig.MailConnection() with { ClientId = " " }).Should().Contain("mcp_servers.mailbox.client_id");
        check.Refusal(DelegatedRig.MailConnection() with { Type = ConnectionTypes.Database, Mode = ConnectionModes.Technical }).Should().BeNull("a technical database is not checked here");
    }

    [Fact]
    public void MailConnectionFields_ClientIdIsAudience_Refused()
    {
        var technical = DelegatedRig.MailConnection() with { Mode = ConnectionModes.Technical, ProbeMailbox = "ceo@example.test" };

        Check(Entra, "client-1").Refusal(technical).Should().Contain("mcp_servers.mailbox.client_id").And.Contain("sign-in");
        Check(Entra, "api://client-1").Refusal(technical).Should().Contain("mcp_servers.mailbox.client_id");
        Check(Entra, "client-1").Refusal(technical with { ClientId = "mail-reader" }).Should().BeNull();
        Check("https://keycloak.example/realms/x", "client-1").Refusal(technical with { ClientId = "mail-reader" }).Should().Contain("Entra");
    }

    private static DelegatedConnectionCheck Check(string authority, string? audience) =>
        new(new TokenAuthorityConfig { Authority = authority, Audience = audience });
}
