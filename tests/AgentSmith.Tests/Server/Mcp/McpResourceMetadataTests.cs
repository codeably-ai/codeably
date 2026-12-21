using AgentSmith.Tests.TestSupport;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Mcp;
using AgentSmith.Tests.Server.Auth;
using FluentAssertions;

namespace AgentSmith.Tests.Server.Mcp;

/// <summary>2026-11-29-c7c2b: the protected-resource document exists only with an authority and a public address.</summary>
public sealed class McpResourceMetadataTests
{
    private const string Authority = "https://login.example.test/tenant/v2.0";

    [Fact]
    public void Document_AnAuthorityAndADashboardUrl_NameTheResourceAndTheIssuer()
    {
        var metadata = Metadata(Authority, "https://dashboard.example.test/");

        metadata.Document()!.Resource.Should().Be("https://dashboard.example.test/api/mcp");
        metadata.Document()!.AuthorizationServers.Should().Equal(Authority);
        metadata.DocumentUrl().Should().Be("https://dashboard.example.test/api/mcp/oauth-protected-resource");
    }

    [Theory]
    [InlineData(null, "https://dashboard.example.test")]
    [InlineData(Authority, null)]
    [InlineData(Authority, "")]
    public void Document_WithoutAnAuthorityOrADashboardUrl_IsNone(string? authority, string? dashboardUrl)
    {
        var metadata = Metadata(authority, dashboardUrl);

        metadata.Document().Should().BeNull();
        metadata.DocumentUrl().Should().BeNull("a challenge then names no document");
    }

    // 2026-12-21-4b12: an empty dashboard_url takes the one origin CODEABLY_DASHBOARD_ORIGIN names.
    [Fact]
    public void Document_NoSettingOneEnvOrigin_IsServedThere()
    {
        var metadata = Metadata(Authority, null, "http://localhost:3000,https://codeably.example.test/");

        metadata.DocumentUrl().Should().Be("https://codeably.example.test/api/mcp/oauth-protected-resource");
    }

    private static McpResourceMetadata Metadata(string? authority, string? dashboardUrl, string? origins = null)
    {
        var config = ProjectScopeUnderTest.Configured();
        config.Dialogue.DashboardUrl = dashboardUrl;
        return new McpResourceMetadata(new TokenAuthorityConfig { Authority = authority },
            new ProjectScopeUnderTest.FixedLoader(config), new ServerContext("agentsmith.yml"), DashboardAddressRig.With(origins));
    }
}
